#include <sqapi.h>
#include "bridge.h"
#include "runtime.h"
#include "bindings.generated.h"
#include "text.h"
#include "devtools.h"
#ifdef _WIN32
#include <Windows.h>
#else
#include <dlfcn.h>
#include <cstdio>
#endif
#include <algorithm>
#include <cmath>
#include <filesystem>
#include <limits>
#include <memory>
#include <cstring>
#include <optional>
#include <stdexcept>
#include <string>
#include <string_view>
#include <array>
#include <thread>
#include <unordered_map>
#include <unordered_set>
#include <chrono>
#include <vector>

namespace {
HSQUIRRELVM vm{};
std::thread::id owner;
unsigned code_page = text::cp1250;
bool active{};
bool stopping{};
int dispatch_depth{};
ManagedApi managed{sizeof(ManagedApi), 3};
int live_functions{};
struct Handle { HSQOBJECT object; int references; };
// Optional native-side filter: only these entity ids (first event argument) and/or at most one dispatch
// per entity every throttle_ms. Filtered emissions never cross into .NET.
struct EventFilter {
    std::unordered_set<int64_t> ids;
    int32_t throttle_ms = 0;
    std::unordered_map<int64_t, int64_t> last_ms;
};
struct Handler { std::string event; HSQOBJECT closure; std::unique_ptr<EventFilter> filter; };
std::unordered_map<int64_t, Handle> handles;
std::unordered_map<int64_t, Handler> handlers;
int64_t next_handle = 1;

struct Stack {
    SQInteger top = sq_gettop(vm);
    ~Stack() { sq_settop(vm, top); }
};
void check_thread() {
    if (!vm || owner != std::this_thread::get_id())
        throw std::runtime_error("G2O API must run on the server thread. Use Server.Post for background work.");
}
std::string utf8(const std::string& input) { return text::to_utf8(input, code_page); }
std::string squirrel_text(const std::string& input) { return text::from_utf8(input, code_page); }
void log_text(const char* message) noexcept {
    try {
        check_thread();
        auto text = squirrel_text(message ? message : "");
        if (auto print = sq_getprintfunc(vm)) print(vm, "%s\n", text.c_str());
    } catch (...) {
#ifdef _WIN32
        OutputDebugStringA(message ? message : "[C#] log failure");
#else
        std::fputs(message ? message : "[C#] log failure", stderr);
        std::fputc('\n', stderr);
#endif
    }
}
std::string last_error() {
    sq_getlasterror(vm);
    const SQChar* error{};
    std::string message = "Squirrel call failed.";
    if (SQ_SUCCEEDED(sq_tostring(vm, -1)) && SQ_SUCCEEDED(sq_getstring(vm, -1, &error)) && error)
        message = utf8(error);
    return message;
}
void require(SQRESULT result) { if (SQ_FAILED(result)) throw std::runtime_error(last_error()); }

// Squirrel strings for every name the bridge looks up (functions, owners, classes, record fields).
// They are created once per csharpStart, because the configured code page can differ between starts,
// so a call no longer converts and allocates its name on every round trip.
struct KeySlot { HSQOBJECT object{}; bool ready{}; };
std::array<KeySlot, std::size(api_bindings)> binding_keys{}, binding_owners{}, binding_classes{};
std::array<std::array<KeySlot, 8>, std::size(api_projections)> projection_keys{};
struct TextHash {
    using is_transparent = void;
    size_t operator()(std::string_view text) const noexcept { return std::hash<std::string_view>{}(text); }
};
std::unordered_map<std::string, HSQOBJECT, TextHash, std::equal_to<>> dynamic_keys;
constexpr size_t dynamic_key_limit = 4096;
void push_key(KeySlot& slot, const char* text) {
    if (slot.ready) { sq_pushobject(vm, slot.object); return; }
    auto key = squirrel_text(text);
    sq_pushstring(vm, key.c_str(), static_cast<SQInteger>(key.size()));
    require(sq_getstackobj(vm, -1, &slot.object));
    sq_addref(vm, &slot.object);
    slot.ready = true;
}
void push_dynamic_key(const char* text) {
    std::string_view view(text);
    if (auto it = dynamic_keys.find(view); it != dynamic_keys.end()) { sq_pushobject(vm, it->second); return; }
    auto key = squirrel_text(std::string(view));
    sq_pushstring(vm, key.c_str(), static_cast<SQInteger>(key.size()));
    if (dynamic_keys.size() < dynamic_key_limit) {
        HSQOBJECT object{};
        require(sq_getstackobj(vm, -1, &object));
        sq_addref(vm, &object);
        dynamic_keys.emplace(std::string(view), object);
    }
}
void release_keys() {
    auto release = [](KeySlot& slot) { if (slot.ready) { sq_release(vm, &slot.object); slot = {}; } };
    for (auto* slots : {&binding_keys, &binding_owners, &binding_classes}) for (auto& slot : *slots) release(slot);
    for (auto& fields : projection_keys) for (auto& slot : fields) release(slot);
    for (auto& [text, object] : dynamic_keys) sq_release(vm, &object);
    dynamic_keys.clear();
}
void push_handle(int64_t id) {
    auto it = handles.find(id);
    if (it == handles.end()) throw std::runtime_error("Squirrel object has been released or belongs to a previous session.");
    sq_pushobject(vm, it->second.object);
}
int32_t __cdecl reference(int64_t id, int32_t delta) noexcept {
    try {
        check_thread();
        auto it = handles.find(id);
        if (it == handles.end() || (delta != 1 && delta != -1)) return -1;
        if (delta == 1) ++it->second.references;
        else if (--it->second.references == 0) {
            sq_release(vm, &it->second.object);
            handles.erase(it);
        }
        return 0;
    } catch (...) { return -1; }
}
void __cdecl free_value(Value* value) noexcept {
    if (!value) return;
    if (value->kind == Kind::String || value->kind == Kind::Blob) delete[] static_cast<char*>(value->data);
    else if (value->kind == Kind::Array || value->kind == Kind::Table) {
        auto children = static_cast<Value*>(value->data);
        for (int32_t i = 0; i < value->length; ++i) free_value(&children[i]);
        delete[] children;
    } else if (value->kind == Kind::Object) reference(value->integer, -1);
    *value = {};
}
void set_string(Value& value, const std::string& text) {
    auto memory = std::make_unique<char[]>(text.size() + 1);
    std::copy(text.begin(), text.end(), memory.get());
    memory[text.size()] = '\0';
    value = {Kind::String, static_cast<int32_t>(text.size()), 0, 0, memory.release()};
}
std::string_view squirrel_string(SQInteger index) {
    const SQChar* result{};
    require(sq_getstring(vm, index, &result));
    return {result, static_cast<size_t>(sq_getsize(vm, index))};
}
void read_value(SQInteger index, Value& value, int depth = 0) {
    switch (sq_gettype(vm, index)) {
    case OT_NULL: value = {}; break;
    case OT_BOOL: {
        SQBool result{}; require(sq_getbool(vm, index, &result));
        value.kind = Kind::Bool; value.integer = result != 0; break;
    }
    case OT_INTEGER: {
        SQInteger result{}; require(sq_getinteger(vm, index, &result));
        value.kind = Kind::Integer; value.integer = result; break;
    }
    case OT_FLOAT: {
        SQFloat result{}; require(sq_getfloat(vm, index, &result));
        value.kind = Kind::Float; value.number = result; break;
    }
    case OT_STRING: {
        set_string(value, text::to_utf8(squirrel_string(index), code_page)); break;
    }
    case OT_ARRAY: {
        if (depth < 16) {
            Stack stack;
            sq_push(vm, index);
            auto count = sq_getsize(vm, -1);
            if (count > 100000) throw std::runtime_error("Squirrel array exceeds bridge limit.");
            value.kind = Kind::Array;
            value.length = static_cast<int32_t>(count);
            value.data = new Value[value.length]{};
            for (int32_t i = 0; i < value.length; ++i) {
                sq_pushinteger(vm, i); require(sq_get(vm, -2));
                read_value(-1, static_cast<Value*>(value.data)[i], depth + 1);
                sq_pop(vm, 1);
            }
            break;
        }
        [[fallthrough]];
    }
    default: {
        HSQOBJECT object{}; require(sq_getstackobj(vm, index, &object));
        const auto id = next_handle++;
        handles.emplace(id, Handle{object, 1});
        sq_addref(vm, &object);
        value.kind = Kind::Object; value.integer = id; break;
    }
    }
}
// JSON's UTF-8 methods store UTF-8 bytes directly in Squirrel strings. Copy containers
// at the boundary so their keys and values use the same encoding as other SDK handles.
void push_transcoded_json(SQInteger index, bool to_utf8, int depth = 0) {
    if (depth > 32) throw std::runtime_error("JSON nesting exceeds the bridge limit.");
    if (index < 0) index += sq_gettop(vm) + 1;
    const auto kind = sq_gettype(vm, index);
    if (kind == OT_STRING) {
        auto source = squirrel_string(index);
        const auto converted = to_utf8 ? text::to_utf8(source, code_page) : text::from_utf8(source, code_page);
        sq_pushstring(vm, converted.data(), static_cast<SQInteger>(converted.size()));
        return;
    }
    if (kind != OT_ARRAY && kind != OT_TABLE) { sq_push(vm, index); return; }
    if (sq_getsize(vm, index) > 100000) throw std::runtime_error("JSON container exceeds the bridge limit.");
    if (kind == OT_ARRAY) sq_newarray(vm, 0);
    else sq_newtable(vm);
    const auto destination = sq_gettop(vm);
    sq_pushnull(vm);
    while (SQ_SUCCEEDED(sq_next(vm, index))) {
        const auto value = sq_gettop(vm);
        if (kind == OT_TABLE) push_transcoded_json(value - 1, to_utf8, depth + 1);
        push_transcoded_json(value, to_utf8, depth + 1);
        if (kind == OT_ARRAY) require(sq_arrayappend(vm, destination));
        else require(sq_newslot(vm, destination, SQFalse));
        sq_pop(vm, 2);
    }
    sq_pop(vm, 1);
}
bool is_primitive(Kind kind) {
    return kind == Kind::Null || kind == Kind::Bool || kind == Kind::Integer || kind == Kind::Float || kind == Kind::String;
}
// Reads the documented fields of a record (table or class instance, e.g. Vec3 or {day, hour, min})
// inside the module and returns them as one positional Kind::Array. No Squirrel handle crosses the bridge.
void read_record(SQInteger index, int32_t projection, Value& value) {
    const auto& shape = api_projections[projection];
    if (index < 0) index = sq_gettop(vm) + index + 1;
    const auto type = sq_gettype(vm, index);
    if (type != OT_TABLE && type != OT_INSTANCE) throw std::runtime_error("Binding returned a non-record value.");
    auto fields = std::make_unique<Value[]>(static_cast<size_t>(shape.count));
    try {
        for (int32_t i = 0; i < shape.count; ++i) {
            push_key(projection_keys[projection][i], shape.fields[i]);
            if (SQ_FAILED(sq_get(vm, index))) throw std::runtime_error(std::string("Record field is missing: ") + shape.fields[i]);
            read_value(-1, fields[i]);
            sq_pop(vm, 1);
            if (!is_primitive(fields[i].kind)) throw std::runtime_error(std::string("Record field is not a primitive: ") + shape.fields[i]);
        }
    } catch (...) {
        for (int32_t i = 0; i < shape.count; ++i) free_value(&fields[i]);
        throw;
    }
    value = {Kind::Array, shape.count, 0, 0, fields.release()};
}
void read_projection(SQInteger index, int32_t projection, Value& value) {
    if (index < 0) index = sq_gettop(vm) + index + 1;
    if (sq_gettype(vm, index) == OT_NULL) { value = {}; return; }
    if (!api_projections[projection].array) { read_record(index, projection, value); return; }
    if (sq_gettype(vm, index) != OT_ARRAY) throw std::runtime_error("Binding returned a non-array value.");
    const auto count = sq_getsize(vm, index);
    if (count > 100000) throw std::runtime_error("Squirrel array exceeds bridge limit.");
    auto items = std::make_unique<Value[]>(static_cast<size_t>(count));
    try {
        for (SQInteger i = 0; i < count; ++i) {
            sq_pushinteger(vm, i); require(sq_get(vm, index));
            read_record(-1, projection, items[i]);
            sq_pop(vm, 1);
        }
    } catch (...) {
        for (SQInteger i = 0; i < count; ++i) free_value(&items[i]);
        throw;
    }
    value = {Kind::Array, static_cast<int32_t>(count), 0, 0, items.release()};
}
// An instance result must belong to the documented class. A class missing from the root table
// (not exposed by this G2O build) is not treated as an error.
void check_result_class(int32_t binding_index) {
    const auto& binding = api_bindings[binding_index];
    if (!binding.result_class[0] || sq_gettype(vm, -1) != OT_INSTANCE) return;
    Stack stack;
    HSQOBJECT instance{}; require(sq_getstackobj(vm, -1, &instance));
    sq_pushroottable(vm);
    push_key(binding_classes[binding_index], binding.result_class);
    if (SQ_FAILED(sq_get(vm, -2)) || sq_gettype(vm, -1) != OT_CLASS) return;
    sq_pushobject(vm, instance);
    if (!sq_instanceof(vm))
        throw std::runtime_error(std::string("Binding returned an instance of an unexpected class: ") + binding.name + " (expected " + binding.result_class + ")");
}

SQInteger function_callback(HSQUIRRELVM);
struct FunctionCapture { int64_t token; };
SQInteger release_function(SQUserPointer pointer, SQInteger) {
    auto* capture = static_cast<FunctionCapture*>(pointer);
    --live_functions;
    if (active && !stopping && managed.reference_function) managed.reference_function(capture->token, -1);
    return 0;
}
void push_value(const Value& value, int depth = 0) {
    if (depth > 32) throw std::runtime_error("Managed value nesting exceeds bridge limit.");
    switch (value.kind) {
    case Kind::Null: sq_pushnull(vm); break;
    case Kind::Bool: sq_pushbool(vm, value.integer != 0); break;
    case Kind::Integer:
        if (value.integer < std::numeric_limits<SQInteger>::min() || value.integer > std::numeric_limits<SQInteger>::max())
            throw std::runtime_error("Integer does not fit this Squirrel architecture.");
        sq_pushinteger(vm, static_cast<SQInteger>(value.integer)); break;
    case Kind::Float:
        if (!std::isfinite(value.number) || value.number < -std::numeric_limits<SQFloat>::max() || value.number > std::numeric_limits<SQFloat>::max())
            throw std::runtime_error("Number does not fit a finite Squirrel float.");
        sq_pushfloat(vm, static_cast<SQFloat>(value.number)); break;
    case Kind::String: {
        auto text = squirrel_text(std::string(static_cast<const char*>(value.data), value.length));
        sq_pushstring(vm, text.data(), static_cast<SQInteger>(text.size())); break;
    }
    case Kind::Array:
        sq_newarray(vm, 0);
        for (int32_t i = 0; i < value.length; ++i) {
            push_value(static_cast<const Value*>(value.data)[i], depth + 1);
            require(sq_arrayappend(vm, -2));
        }
        break;
    case Kind::Table:
        if (value.length % 2 != 0) throw std::runtime_error("Invalid table payload.");
        sq_newtable(vm);
        for (int32_t i = 0; i < value.length; i += 2) {
            push_value(static_cast<const Value*>(value.data)[i], depth + 1);
            push_value(static_cast<const Value*>(value.data)[i + 1], depth + 1);
            require(sq_newslot(vm, -3, SQFalse));
        }
        break;
    case Kind::Object: push_handle(value.integer); break;
    case Kind::Blob: {
        if (value.length < 0 || value.length > 32 * 1024 * 1024) throw std::runtime_error("Blob exceeds the 32 MB packet limit.");
        void* bytes = SqModule::api->createblob(vm, value.length);
        if (!bytes && value.length) throw std::runtime_error("Cannot allocate Squirrel blob.");
        if (value.length) std::memcpy(bytes, value.data, value.length);
        break;
    }
    case Kind::Function: {
        if (!managed.reference_function || managed.reference_function(value.integer, 1) != 0)
            throw std::runtime_error("Managed callback is no longer available.");
        auto* capture = static_cast<FunctionCapture*>(sq_newuserdata(vm, sizeof(FunctionCapture)));
        capture->token = value.integer;
        ++live_functions;
        sq_setreleasehook(vm, -1, release_function);
        sq_newclosure(vm, function_callback, 1);
        break;
    }
    default: throw std::runtime_error("Unknown bridge value kind.");
    }
}
// Logs a slow-call warning and anything the watchdog thread queued (it may not touch the VM itself).
void log_devtools(const std::string& warning) {
    if (!warning.empty()) log_text(("[C#] " + warning).c_str());
    for (const auto& message : devtools::take_messages()) log_text(("[C#] " + message).c_str());
}
// Calls into C# with the Squirrel arguments [first, last] and pushes the result. Token 0 is the
// [ScriptExport] dispatcher (csharpCall), other tokens are C# functions passed to Squirrel.
SQInteger call_managed(int64_t token, SQInteger first, SQInteger last, std::string label) {
    const auto count = first <= last ? last - first + 1 : 0;
    std::vector<Value> arguments(static_cast<size_t>(count));
    Value* result{};
    ++dispatch_depth;
    std::string warning;
    try {
        for (SQInteger i = 0; i < count; ++i) read_value(first + i, arguments[static_cast<size_t>(i)]);
        int status;
        {
            devtools::ManagedCall call(std::move(label));
            status = managed.invoke_function(token, arguments.data(), static_cast<int32_t>(count), &result);
            warning = call.finish();
        }
        if (status != 0) {
            std::string error = result && result->kind == Kind::String ? std::string(static_cast<char*>(result->data), result->length) : "Managed function failed.";
            throw std::runtime_error(error);
        }
        if (result) push_value(*result); else sq_pushnull(vm);
        if (result) managed.free_function_result(result);
        for (auto& argument : arguments) free_value(&argument);
        --dispatch_depth;
        log_devtools(warning);
        return 1;
    } catch (const std::exception& error) {
        if (result) managed.free_function_result(result);
        for (auto& argument : arguments) free_value(&argument);
        --dispatch_depth;
        log_devtools(warning);
        auto message = squirrel_text(error.what());
        return sq_throwerror(vm, message.c_str());
    } catch (...) {
        if (result) managed.free_function_result(result);
        for (auto& argument : arguments) free_value(&argument);
        --dispatch_depth;
        return sq_throwerror(vm, "Managed function bridge failed.");
    }
}
SQInteger function_callback(HSQUIRRELVM callback_vm) {
    if (!active || stopping || callback_vm != vm) { sq_pushnull(callback_vm); return 1; }
    SQUserPointer pointer{};
    if (SQ_FAILED(sq_getuserdata(vm, -1, &pointer, nullptr))) return sq_throwerror(vm, "Missing callback capture.");
    auto token = static_cast<FunctionCapture*>(pointer)->token;
    // Arguments sit between the environment (1) and the captured userdata (top).
    return call_managed(token, 2, sq_gettop(vm) - 1, "callback");
}
// csharpCall(name, ...): calls a C# method marked [ScriptExport(name)] from any Squirrel script.
SQInteger export_call(HSQUIRRELVM call_vm) {
    if (call_vm != vm) return sq_throwerror(call_vm, "Wrong VM.");
    if (!active || stopping || !managed.invoke_function) return sq_throwerror(vm, "C# gamemode is not running.");
    const SQChar* name{};
    if (sq_gettop(vm) < 2 || sq_gettype(vm, 2) != OT_STRING || SQ_FAILED(sq_getstring(vm, 2, &name)))
        return sq_throwerror(vm, "csharpCall(name, ...) expects the exported function name first.");
    std::string label = "csharpCall " + std::string(name);
    return call_managed(0, 2, sq_gettop(vm), std::move(label));
}
// Reads the result at the top of the stack as the binding describes it: projected record,
// or a plain value whose instance class and kind are checked.
void finish_binding_result(int32_t binding_index, Value& output) {
    const auto& binding = api_bindings[binding_index];
    if (binding.text_mode == BindingTextMode::DumpUtf8)
        set_string(output, text::to_utf8(squirrel_string(-1), text::utf8));
    else if (binding.text_mode == BindingTextMode::ParseUtf8 && code_page != text::utf8) {
        push_transcoded_json(-1, false);
        read_value(-1, output);
    }
    else if (binding.projection >= 0) read_projection(-1, binding.projection, output);
    else {
        check_result_class(binding_index);
        read_value(-1, output);
    }
    if (binding.result_kinds && !(binding.result_kinds & (1u << static_cast<int>(output.kind)))) {
        free_value(&output);
        throw std::runtime_error(std::string("Binding return type mismatch: ") + binding.name);
    }
}
// Batch: args[0] = array of binding ids (root functions taking one integer id), args[1] = array of
// entity ids. Every binding runs for every id inside the module; the result is one row-major
// array [entity0: binding0..m-1, entity1: ...]. N x M getters cost one bridge round trip.
void run_batch(const Value* args, int32_t count, Value& output) {
    if (count != 2 || args[0].kind != Kind::Array || args[1].kind != Kind::Array)
        throw std::runtime_error("Batch expects an array of binding ids and an array of entity ids.");
    const auto* ids = static_cast<const Value*>(args[0].data);
    const auto* entities = static_cast<const Value*>(args[1].data);
    const int32_t columns = args[0].length, rows = args[1].length;
    if (columns < 1 || columns > 64 || rows < 0 || static_cast<int64_t>(rows) * columns > 100000)
        throw std::runtime_error("Batch size exceeds bridge limit.");
    for (int32_t j = 0; j < columns; ++j) {
        if (ids[j].kind != Kind::Integer || ids[j].integer < 0 || ids[j].integer >= static_cast<int64_t>(std::size(api_bindings)))
            throw std::runtime_error("Unknown SDK binding id in batch.");
        const auto& binding = api_bindings[ids[j].integer];
        const auto allowed = binding.argument_kinds[0];
        if (binding.operation != Operation::Call || binding.owner[0] || binding.minimum > 1 || (binding.maximum >= 0 && binding.maximum < 1)
            || (allowed && !(allowed & (1u << static_cast<int>(Kind::Integer)))))
            throw std::runtime_error(std::string("Binding cannot be batched: ") + binding.name);
    }
    for (int32_t i = 0; i < rows; ++i)
        if (entities[i].kind != Kind::Integer) throw std::runtime_error("Batch entity ids must be integers.");
    const auto total = static_cast<size_t>(rows) * static_cast<size_t>(columns);
    auto results = std::make_unique<Value[]>(std::max<size_t>(total, 1));
    try {
        for (int32_t i = 0; i < rows; ++i)
            for (int32_t j = 0; j < columns; ++j) {
                Stack stack;
                const auto index = static_cast<int32_t>(ids[j].integer);
                sq_pushroottable(vm);
                push_key(binding_keys[index], api_bindings[index].name);
                require(sq_get(vm, -2));
                sq_pushroottable(vm);
                push_value(entities[i]);
                require(sq_call(vm, 2, SQTrue, SQTrue));
                finish_binding_result(index, results[static_cast<size_t>(i) * columns + j]);
            }
    } catch (...) {
        for (size_t k = 0; k < total; ++k) free_value(&results[k]);
        throw;
    }
    output = {Kind::Array, static_cast<int32_t>(total), 0, 0, results.release()};
}

// Snapshot columns use the same binding IDs and order as the SDK's generic batch fallback.
struct SnapshotGetters {
    SQInteger root;
    const int32_t* columns;

    template <class Reader>
    auto read(int column, int32_t entity, Reader reader) const {
        const auto index = columns[column];
        push_key(binding_keys[index], api_bindings[index].name);
        require(sq_get(vm, root));
        sq_push(vm, root);
        sq_pushinteger(vm, entity);
        require(sq_call(vm, 2, SQTrue, SQTrue));
        auto value = reader(api_bindings[index]);
        sq_pop(vm, 2);
        return value;
    }
};

int32_t snapshot_integer(const ApiBinding& binding) {
    SQInteger value{};
    if (sq_gettype(vm, -1) != OT_INTEGER || SQ_FAILED(sq_getinteger(vm, -1, &value))
        || value < std::numeric_limits<int32_t>::min() || value > std::numeric_limits<int32_t>::max())
        throw std::runtime_error(std::string("Expected a 32-bit integer from ") + binding.name);
    return static_cast<int32_t>(value);
}

std::optional<int32_t> snapshot_optional_integer(const ApiBinding& binding) {
    if (sq_gettype(vm, -1) == OT_NULL) return std::nullopt;
    return snapshot_integer(binding);
}

bool snapshot_bool(const ApiBinding& binding) {
    SQBool value{};
    if (sq_gettype(vm, -1) != OT_BOOL || SQ_FAILED(sq_getbool(vm, -1, &value)))
        throw std::runtime_error(std::string("Expected a boolean from ") + binding.name);
    return value != 0;
}

bool snapshot_position(const ApiBinding& binding, SnapshotRow& row) {
    const auto type = sq_gettype(vm, -1);
    if (type == OT_NULL) return false;
    if ((type != OT_TABLE && type != OT_INSTANCE) || binding.projection < 0
        || api_projections[binding.projection].array || api_projections[binding.projection].count != 3)
        throw std::runtime_error("Expected a position with three coordinates.");
    const auto index = sq_gettop(vm);
    const auto& shape = api_projections[binding.projection];
    float* const coordinates[] = {&row.x, &row.y, &row.z};
    for (int i = 0; i < 3; ++i) {
        push_key(projection_keys[binding.projection][i], shape.fields[i]);
        require(sq_get(vm, index));
        SQFloat value{};
        if (sq_gettype(vm, -1) != OT_FLOAT || SQ_FAILED(sq_getfloat(vm, -1, &value))
            || !std::isfinite(value) || std::abs(value) > std::numeric_limits<float>::max())
            throw std::runtime_error("Expected a finite float coordinate.");
        *coordinates[i] = static_cast<float>(value);
        sq_pop(vm, 1);
    }
    return true;
}

void run_snapshot(SnapshotKind kind, const Value* args, int32_t count, Value& output) {
    constexpr int32_t column_count = 7;
    constexpr int32_t column_bytes = column_count * sizeof(int32_t);
    constexpr int32_t row_bytes = sizeof(SnapshotRow);
    if ((kind != SnapshotKind::Characters && kind != SnapshotKind::Npcs) || count != 2
        || args[0].kind != Kind::Blob || !args[0].data || args[0].length != column_bytes
        || args[1].kind != Kind::Blob || !args[1].data || args[1].length < 0
        || args[1].length % row_bytes != 0 || args[1].length / row_bytes > 100000 / column_count)
        throw std::runtime_error("Invalid snapshot buffers.");
    const auto* columns = static_cast<const int32_t*>(args[0].data);
    for (int i = 0; i < column_count; ++i) {
        if (columns[i] < 0 || static_cast<size_t>(columns[i]) >= std::size(api_bindings))
            throw std::runtime_error("Unknown snapshot binding id.");
        const auto& binding = api_bindings[columns[i]];
        if (binding.operation != Operation::Call || binding.owner[0] || binding.minimum != 1 || binding.maximum != 1)
            throw std::runtime_error("Snapshot requires root getters with one argument.");
    }

    auto* rows = static_cast<SnapshotRow*>(args[1].data);
    const auto row_count = args[1].length / row_bytes;
    std::unordered_map<std::string, int32_t, TextHash, std::equal_to<>> worlds;
    sq_pushroottable(vm);
    const SnapshotGetters getter{sq_gettop(vm), columns};
    const auto world_index = [&](const ApiBinding&) {
        if (sq_gettype(vm, -1) == OT_NULL) return int32_t{-1};
        const SQChar* text{};
        if (sq_gettype(vm, -1) != OT_STRING || SQ_FAILED(sq_getstring(vm, -1, &text)))
            throw std::runtime_error("Expected a world name.");
        const std::string_view name(text, static_cast<size_t>(sq_getsize(vm, -1)));
        if (auto match = worlds.find(name); match != worlds.end()) return match->second;
        const auto next = static_cast<int32_t>(worlds.size());
        return worlds.emplace(std::string(name), next).first->second;
    };

    for (int32_t i = 0; i < row_count; ++i) {
        auto& row = rows[i];
        const int32_t id = row.entity_id;
        row = {};
        row.world_index = -1;
        row.host = -1;
        const auto position = [&](const ApiBinding& binding) { return snapshot_position(binding, row); };
        std::optional<int32_t> health;
        if (kind == SnapshotKind::Npcs) {
            if (getter.read(0, id, snapshot_bool)) row.flags |= Dead;
            row.host = getter.read(1, id, snapshot_optional_integer).value_or(-1);
            if (getter.read(2, id, position)) row.flags |= HasPosition;
            row.pending_actions = getter.read(3, id, snapshot_integer);
            row.mode_or_virtual_world = getter.read(4, id, snapshot_integer);
            health = getter.read(5, id, snapshot_optional_integer);
            row.max_health = getter.read(6, id, snapshot_optional_integer).value_or(0);
        } else {
            if (getter.read(0, id, snapshot_bool)) row.flags |= Spawned;
            if (getter.read(1, id, snapshot_bool)) row.flags |= Dead;
            health = getter.read(2, id, snapshot_optional_integer);
            row.max_health = getter.read(3, id, snapshot_optional_integer).value_or(0);
            if (getter.read(4, id, position)) row.flags |= HasPosition;
            row.world_index = getter.read(5, id, world_index);
            row.mode_or_virtual_world = getter.read(6, id, snapshot_optional_integer).value_or(0);
        }
        row.health = health.value_or(0);
        if (health.has_value()) row.flags |= HasHealth;
    }
    output.kind = Kind::Array;
    if (!worlds.empty()) {
        output.data = new Value[worlds.size()]{};
        output.length = static_cast<int32_t>(worlds.size());
        for (const auto& [name, index] : worlds) set_string(static_cast<Value*>(output.data)[index], utf8(name));
    }
}

int32_t __cdecl invoke(Operation op, int64_t target, const char* name, const Value* args, int32_t count, Value* output) noexcept {
    *output = {};
    devtools::count_bridge_call();
    try {
        check_thread();
        Stack stack;
        if (count < 0 || count > 1024) throw std::runtime_error("Invalid argument count.");
        const ApiBinding* binding{};
        int32_t binding_index = -1;
        if (op == Operation::Binding) {
            if (!count || args[0].kind != Kind::Integer || args[0].integer < 0 || args[0].integer >= static_cast<int64_t>(std::size(api_bindings)))
                throw std::runtime_error("Unknown SDK binding id.");
            binding_index = static_cast<int32_t>(args[0].integer);
            binding = &api_bindings[binding_index];
            ++args; --count;
            if (count < binding->minimum || (binding->maximum >= 0 && count > binding->maximum))
                throw std::runtime_error(std::string("Binding argument count mismatch: ") + binding->name);
            for (int i = 0; i < count && i < static_cast<int>(binding->argument_kinds.size()); ++i) {
                auto allowed = binding->argument_kinds[i];
                if (allowed && !(allowed & (1u << static_cast<int>(args[i].kind))))
                    throw std::runtime_error(std::string("Binding argument type mismatch: ") + binding->name);
            }
            op = binding->operation;
            name = binding->name;
        }
        if (op == Operation::Batch) { run_batch(args, count, *output); return 0; }
        if (op == Operation::Snapshot) { run_snapshot(static_cast<SnapshotKind>(target), args, count, *output); return 0; }
        if (op == Operation::HasFunction) {
            sq_pushroottable(vm);
            sq_pushstring(vm, name, -1);
            bool callable = false;
            const auto found = SqModule::api->rawget ? sq_rawget(vm, -2) : sq_get(vm, -2);
            if (SQ_SUCCEEDED(found)) {
                const auto type = sq_gettype(vm, -1);
                callable = type == OT_CLOSURE || type == OT_NATIVECLOSURE;
            } else if (SqModule::api->reseterror) sq_reseterror(vm);
            *output = {Kind::Bool, 0, callable ? 1 : 0, 0, nullptr};
            return 0;
        }
        if (op == Operation::Identity) {
            if (count != 1) throw std::runtime_error("Identity expects one value.");
            push_value(args[0]); read_value(-1, *output); return 0;
        }
        if (op == Operation::Compile) {
            if (count != 1 || args[0].kind != Kind::String) throw std::runtime_error("Expected script source.");
            auto source = squirrel_text(std::string(static_cast<const char*>(args[0].data), args[0].length));
            require(sq_compilebuffer(vm, source.data(), static_cast<SQInteger>(source.size()), "CSharp.Bindings", SQTrue));
            sq_pushroottable(vm); require(sq_call(vm, 1, SQTrue, SQTrue));
            read_value(-1, *output); return 0;
        }
        if (op == Operation::CallValue) {
            push_handle(target); sq_pushroottable(vm);
            for (int i = 0; i < count; ++i) push_value(args[i]);
            require(sq_call(vm, count + 1, SQTrue, SQTrue)); read_value(-1, *output); return 0;
        }
        if (op == Operation::BlobBytes) {
            push_handle(target);
            auto length = SqModule::api->getblobsize(vm, -1);
            if (length < 0 || length > 32 * 1024 * 1024) throw std::runtime_error("Invalid blob length.");
            SQUserPointer bytes{}; require(SqModule::api->getblob(vm, -1, &bytes));
            auto memory = std::make_unique<char[]>(static_cast<size_t>(length));
            if (length) std::memcpy(memory.get(), bytes, static_cast<size_t>(length));
            *output = {Kind::Blob, static_cast<int32_t>(length), 0, 0, memory.release()}; return 0;
        }
        if (op == Operation::GetClass) {
            push_handle(target); require(sq_getclass(vm, -1)); read_value(-1, *output); return 0;
        }
        if (op == Operation::TypeInfo) {
            push_handle(target);
            auto type = sq_gettype(vm, -1);
            if (type == OT_CLASS) set_string(*output, "class");
            else if (type == OT_CLOSURE || type == OT_NATIVECLOSURE) set_string(*output, "function");
            else if (type == OT_TABLE) set_string(*output, "table");
            else if (type == OT_INSTANCE) {
                HSQOBJECT instance{}; require(sq_getstackobj(vm, -1, &instance));
                bool found = false;
                for (auto candidate : api_class_names) {
                    Stack candidate_stack;
                    sq_pushroottable(vm); sq_pushstring(vm, candidate, -1);
                    if (SQ_FAILED(sq_get(vm, -2)) || sq_gettype(vm, -1) != OT_CLASS) continue;
                    sq_pushobject(vm, instance);
                    if (sq_instanceof(vm)) { set_string(*output, candidate); found = true; break; }
                }
                if (!found) set_string(*output, "instance");
            } else set_string(*output, "opaque");
            return 0;
        }
        if (op == Operation::Entries) {
            push_handle(target); sq_pushnull(vm);
            std::vector<Value> entries;
            try {
                while (SQ_SUCCEEDED(sq_next(vm, -2))) {
                    if (entries.size() >= 100000) throw std::runtime_error("Table exceeds bridge limit.");
                    entries.emplace_back(); read_value(-2, entries.back());
                    entries.emplace_back(); read_value(-1, entries.back()); sq_pop(vm, 2);
                }
                auto memory = std::make_unique<Value[]>(entries.size());
                std::copy(entries.begin(), entries.end(), memory.get());
                *output = {Kind::Array, static_cast<int32_t>(entries.size()), 0, 0, memory.release()};
                return 0;
            } catch (...) { for (auto& value : entries) free_value(&value); throw; }
        }
        SQInteger utf8_argument = 0;
        if (binding && binding->text_mode == BindingTextMode::DumpUtf8 && code_page != text::utf8) {
            push_value(args[0]);
            push_transcoded_json(-1, true);
            utf8_argument = sq_gettop(vm);
        }
        if (op == Operation::Constant) {
            sq_pushconsttable(vm);
            if (binding && binding->owner[0]) {
                push_key(binding_owners[binding_index], binding->owner);
                require(sq_get(vm, -2));
            } else if (!binding && name) {
                if (const char* member = std::strchr(name, '.')) {
                    sq_pushstring(vm, name, static_cast<SQInteger>(member - name));
                    require(sq_get(vm, -2));
                    name = member + 1;
                }
            }
        }
        else if (target) push_handle(target);
        else if (binding && binding->owner[0]) {
            sq_pushroottable(vm); push_key(binding_owners[binding_index], binding->owner); require(sq_get(vm, -2));
        }
        else sq_pushroottable(vm);
        if (name) {
            if (binding) push_key(binding_keys[binding_index], name);
            else push_dynamic_key(name);
        } else {
            if (count < 1) throw std::runtime_error("Missing object key.");
            push_value(args[0]);
        }
        if (op == Operation::Set) {
            int position = name ? 0 : 1;
            if (count != position + 1) throw std::runtime_error("Set expects exactly one value.");
            push_value(args[position]);
            require(sq_set(vm, -3));
        } else {
            require(sq_get(vm, -2));
            if (op == Operation::Call) {
                // [environment, callable] -> [callable, environment, args...]
                sq_push(vm, -2);
                for (int32_t i = 0; i < count; ++i) {
                    if (i == 0 && utf8_argument) sq_push(vm, utf8_argument);
                    else if (i == 0 && binding && binding->text_mode == BindingTextMode::ParseUtf8)
                        sq_pushstring(vm, static_cast<const char*>(args[i].data), args[i].length);
                    else push_value(args[i]);
                }
                require(sq_call(vm, count + 1, SQTrue, SQTrue));
            } else if (op != Operation::Get && op != Operation::Constant) {
                throw std::runtime_error("Unknown bridge operation.");
            }
            if (binding) finish_binding_result(binding_index, *output);
            else read_value(-1, *output);
        }
        return 0;
    } catch (const std::exception& error) {
        free_value(output);
        try { set_string(*output, error.what()); } catch (...) {}
        return -1;
    } catch (...) { free_value(output); return -1; }
}

SQInteger event_callback(HSQUIRRELVM event_vm) {
    if (!active || stopping || event_vm != vm) return 0;
    const auto count = sq_gettop(vm) - 3; // environment + captured token + captured argument shape
    if (count < 0) return 0;
    // sq_newclosure binds free variables in reverse push order: [..., shape, token].
    SQInteger token{}, shape{};
    sq_getinteger(vm, -1, &token);
    sq_getinteger(vm, -2, &shape);
    if (shape >= static_cast<SQInteger>(std::size(api_event_shapes))) shape = -1;
    auto handler = handlers.find(token);
    if (handler == handlers.end()) return 0;
    if (auto* filter = handler->second.filter.get()) {
        // The first argument identifies the player/NPC; events without an integer first argument are not filtered by id.
        SQInteger entity = 0;
        const bool has_entity = count > 0 && sq_gettype(vm, 2) == OT_INTEGER && SQ_SUCCEEDED(sq_getinteger(vm, 2, &entity));
        if (!filter->ids.empty() && has_entity && !filter->ids.contains(entity)) return 0;
        if (filter->throttle_ms > 0) {
            const int64_t now = std::chrono::duration_cast<std::chrono::milliseconds>(std::chrono::steady_clock::now().time_since_epoch()).count();
            auto [last, inserted] = filter->last_ms.try_emplace(has_entity ? entity : -1, now);
            if (!inserted) {
                if (now - last->second < filter->throttle_ms) return 0;
                last->second = now;
            }
        }
    }
    std::vector<Value> args(static_cast<size_t>(count));
    ++dispatch_depth;
    std::string warning;
    try {
        // Arguments are read once per native handler; C# fans them out to every subscriber of the group.
        for (SQInteger i = 0; i < count; ++i) {
            int32_t projection = -1;
            if (shape >= 0 && i < api_event_shapes[shape].count) projection = api_event_shapes[shape].arguments[static_cast<size_t>(i)];
            if (projection >= 0) read_projection(i + 2, projection, args[static_cast<size_t>(i)]);
            else read_value(i + 2, args[static_cast<size_t>(i)]);
        }
        devtools::ManagedCall call(handler->second.event);
        managed.dispatch(token, args.data(), static_cast<int32_t>(count));
        warning = call.finish();
    } catch (const std::exception& error) { log_text(error.what()); }
    for (auto& arg : args) free_value(&arg);
    --dispatch_depth;
    log_devtools(warning);
    return 0;
}
// Native filter for an event subscription (see EventFilter). ids == nullptr/count 0 and throttle 0 removes it.
int32_t __cdecl set_filter(int64_t token, const int64_t* ids, int32_t count, int32_t throttle_ms) noexcept {
    try {
        check_thread();
        auto handler = handlers.find(token);
        if (handler == handlers.end() || count < 0 || throttle_ms < 0) return -1;
        if (count == 0 && throttle_ms == 0) { handler->second.filter.reset(); return 0; }
        auto filter = std::make_unique<EventFilter>();
        for (int32_t i = 0; i < count; ++i) filter->ids.insert(ids[i]);
        filter->throttle_ms = throttle_ms;
        handler->second.filter = std::move(filter);
        return 0;
    } catch (...) { return -1; }
}
int32_t __cdecl subscribe(const char* event, int64_t token, int32_t priority, int32_t shape) noexcept {
    HSQOBJECT closure{};
    bool retained = false;
    try {
        check_thread(); Stack stack;
        if (handlers.contains(token) || token > std::numeric_limits<SQInteger>::max()) return -1;
        if (shape >= 0 && (shape >= static_cast<int32_t>(std::size(api_event_shapes)) || std::strcmp(api_event_shapes[shape].event, event) != 0))
            throw std::runtime_error("Event argument shape does not belong to this event.");
        auto text = squirrel_text(event);
        sq_pushroottable(vm);
        sq_pushstring(vm, "addEventHandler", -1); require(sq_get(vm, -2));
        sq_pushroottable(vm);
        sq_pushstring(vm, text.c_str(), static_cast<SQInteger>(text.size()));
        sq_pushinteger(vm, static_cast<SQInteger>(token));
        sq_pushinteger(vm, shape < 0 ? -1 : shape);
        sq_newclosure(vm, event_callback, 2);
        require(sq_getstackobj(vm, -1, &closure));
        sq_addref(vm, &closure); retained = true;
        sq_pushinteger(vm, priority);
        require(sq_call(vm, 4, SQTrue, SQTrue));
        SQBool ok{}; require(sq_getbool(vm, -1, &ok));
        if (!ok) throw std::runtime_error("G2O rejected addEventHandler.");
        handlers.emplace(token, Handler{std::move(text), closure, nullptr});
        return 0;
    } catch (const std::exception& error) {
        if (retained) sq_release(vm, &closure);
        log_text(error.what()); return -1;
    } catch (...) { if (retained) sq_release(vm, &closure); return -1; }
}
int32_t __cdecl unsubscribe(int64_t token) noexcept {
    try {
        check_thread(); Stack stack;
        auto it = handlers.find(token);
        if (it == handlers.end()) return 0;
        sq_pushroottable(vm);
        sq_pushstring(vm, "removeEventHandler", -1); require(sq_get(vm, -2));
        sq_pushroottable(vm);
        sq_pushstring(vm, it->second.event.c_str(), static_cast<SQInteger>(it->second.event.size()));
        sq_pushobject(vm, it->second.closure);
        require(sq_call(vm, 3, SQTrue, SQTrue));
        SQBool ok{}; require(sq_getbool(vm, -1, &ok));
        if (!ok) throw std::runtime_error("G2O rejected removeEventHandler.");
        sq_release(vm, &it->second.closure);
        handlers.erase(it);
        return 0;
    } catch (const std::exception& error) { log_text(error.what()); return -1; }
    catch (...) { return -1; }
}
NativeApi native{sizeof(NativeApi), 8, invoke, free_value, reference, subscribe, unsubscribe, log_text, set_filter};

void stop() {
    check_thread();
    if (dispatch_depth) throw std::runtime_error("Stop C# outside a running C# event handler.");
    if (stopping) return;
    stopping = true;
    if (active && managed.stop) managed.stop();
    active = false;
    std::vector<int64_t> tokens;
    for (const auto& [token, handler] : handlers) tokens.push_back(token);
    for (auto token : tokens) unsubscribe(token);
    for (auto& [id, handle] : handles) sq_release(vm, &handle.object);
    handles.clear();
    release_keys();
    sq_collectgarbage(vm);
    stopping = false;
}
// Directory of this module file; the .NET host lives in its "csharp" subdirectory.
std::filesystem::path module_directory() {
#ifdef _WIN32
    HMODULE module{};
    if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                            reinterpret_cast<LPCWSTR>(&module_directory), &module))
        throw std::runtime_error("Cannot locate C# module.");
    std::vector<wchar_t> buffer(32768);
    auto length = GetModuleFileNameW(module, buffer.data(), static_cast<DWORD>(buffer.size()));
    if (!length || length == buffer.size()) throw std::runtime_error("Cannot locate module directory.");
    return std::filesystem::path(std::wstring(buffer.data(), length)).parent_path();
#else
    Dl_info info{};
    if (!dladdr(reinterpret_cast<const void*>(&module_directory), &info) || !info.dli_fname)
        throw std::runtime_error("Cannot locate C# module.");
    return std::filesystem::absolute(std::filesystem::path(info.dli_fname)).parent_path();
#endif
}
// UTF-8 std::string <-> filesystem path, the same on Windows (wide paths) and Linux.
std::filesystem::path utf8_path(const std::string& value) { return std::filesystem::path(std::u8string(value.begin(), value.end())); }
std::string path_utf8(const std::filesystem::path& value) { auto text = value.u8string(); return std::string(text.begin(), text.end()); }
// Parameters of the last csharpStart, reused by hot reload.
struct StartParameters { std::string assembly; std::string type; bool watch{}; };
StartParameters started;
bool reload_pending{};
HSQOBJECT tick_closure{};
bool tick_registered{};

void start_managed(bool reload) {
    if (active) throw std::runtime_error("C# gamemode is already started.");
    if (!handlers.empty()) throw std::runtime_error("Previous event handlers could not be removed. Restart the server.");
    const auto initialize = load_managed_host(module_directory());
    // Allow API calls and event registration during the managed Start method.
    active = true;
    const int32_t flags = (started.watch ? StartWatch : 0) | (reload ? StartReload : 0);
    if (initialize(&native, &managed, started.assembly.c_str(), started.type.c_str(), flags) != 0) {
        stop();
        throw std::runtime_error("C# initialization failed. See the managed error above.");
    }
}

// Runs from the module's own onTick handler, i.e. outside any C# dispatch: stop the old gamemode,
// then let the host load the new build or restore the last working package.
void reload_now() {
    reload_pending = false;
    log_text("[C#] Hot reload: restarting the gamemode.");
    try {
        stop();
        start_managed(true);
    } catch (const std::exception& error) { log_text(error.what()); }
}
SQInteger native_tick(HSQUIRRELVM tick_vm) {
    if (tick_vm != vm || dispatch_depth || stopping || started.assembly.empty()) return 0;
    devtools::count_tick();
    log_devtools({}); // watchdog reports queued while the game thread was stuck
    bool requested = reload_pending;
    if (!requested && managed.control) requested = managed.control(0) == 1; // file watcher or Server.RequestReload
    if (requested) reload_now();
    return 0;
}
// The module's own lightweight onTick handler (one per csharpStart/csharpStop pair, kept across reloads).
void register_tick() {
    if (tick_registered) return;
    Stack stack;
    sq_pushroottable(vm);
    sq_pushstring(vm, "addEventHandler", -1); require(sq_get(vm, -2));
    sq_pushroottable(vm);
    sq_pushstring(vm, "onTick", -1);
    sq_newclosure(vm, native_tick, 0);
    require(sq_getstackobj(vm, -1, &tick_closure));
    sq_addref(vm, &tick_closure);
    sq_pushinteger(vm, std::numeric_limits<int32_t>::max()); // after every other tick handler
    try {
        require(sq_call(vm, 4, SQTrue, SQTrue));
        SQBool ok{}; require(sq_getbool(vm, -1, &ok));
        if (!ok) throw std::runtime_error("G2O rejected the module tick handler.");
    } catch (...) { sq_release(vm, &tick_closure); throw; }
    tick_registered = true;
}
void unregister_tick() {
    if (!tick_registered) return;
    Stack stack;
    sq_pushroottable(vm);
    sq_pushstring(vm, "removeEventHandler", -1); require(sq_get(vm, -2));
    sq_pushroottable(vm);
    sq_pushstring(vm, "onTick", -1);
    sq_pushobject(vm, tick_closure);
    require(sq_call(vm, 3, SQTrue, SQTrue));
    sq_release(vm, &tick_closure);
    tick_registered = false;
}

// csharpStart(assemblyPath, typeName, codePage = 1250, hotReload = false)
SQInteger start_script(HSQUIRRELVM) {
    try {
        check_thread();
        if (active) throw std::runtime_error("C# gamemode is already started.");
        const SQChar* assembly{}; const SQChar* type{};
        require(sq_getstring(vm, 2, &assembly)); require(sq_getstring(vm, 3, &type));
        if (sq_gettop(vm) >= 4) {
            SQInteger page{}; require(sq_getinteger(vm, 4, &page));
            if (page != 1250 && page != 65001) throw std::runtime_error("Supported code pages: 1250 and 65001.");
            code_page = static_cast<unsigned>(page);
        }
        bool watch = false;
        if (sq_gettop(vm) >= 5) { SQBool value{}; require(sq_getbool(vm, 5, &value)); watch = value != 0; }
        started = {path_utf8(std::filesystem::absolute(utf8_path(utf8(assembly)))), utf8(type), watch};
        reload_pending = false;
        start_managed(false);
        register_tick();
        devtools::start(dotnet_root());
        sq_pushbool(vm, SQTrue); return 1;
    } catch (const std::exception& error) {
        auto text = squirrel_text(error.what());
        return sq_throwerror(vm, text.c_str());
    }
}
SQInteger stop_script(HSQUIRRELVM) {
    try {
        stop();
        if (managed.control) managed.control(1);
        devtools::stop();
        unregister_tick();
        started = {};
        return 0;
    }
    catch (const std::exception& error) { auto text = squirrel_text(error.what()); return sq_throwerror(vm, text.c_str()); }
}
// csharpDiagnostics(): log a snapshot (PID, game thread TID, memory, GC, subscriptions).
// csharpDump(): write a full memory dump (dumps/csharp-*.dmp) for Visual Studio.
SQInteger control_script(int32_t command) {
    if (!active || !managed.control) return sq_throwerror(vm, "C# gamemode is not running.");
    if (managed.control(command) != 0) return sq_throwerror(vm, "C# diagnostics failed; see the server log.");
    sq_pushbool(vm, SQTrue); return 1;
}
SQInteger diagnostics_script(HSQUIRRELVM) { return control_script(2); }
SQInteger dump_script(HSQUIRRELVM) { return control_script(3); }
// csharpWatchdog(slowMs, hangMs = 10000, dumpOnHang = true): thresholds of the native watchdog (0 = off).
SQInteger watchdog_script(HSQUIRRELVM) {
    devtools::Settings settings = devtools::settings();
    SQInteger value{}; SQBool flag{};
    if (sq_gettop(vm) >= 2 && SQ_SUCCEEDED(sq_getinteger(vm, 2, &value))) settings.slow_ms = static_cast<int32_t>(std::max<SQInteger>(0, value));
    if (sq_gettop(vm) >= 3 && SQ_SUCCEEDED(sq_getinteger(vm, 3, &value))) settings.hang_ms = static_cast<int32_t>(std::max<SQInteger>(0, value));
    if (sq_gettop(vm) >= 4 && SQ_SUCCEEDED(sq_getbool(vm, 4, &flag))) settings.dump_on_hang = flag != 0;
    devtools::configure(settings);
    sq_pushbool(vm, SQTrue); return 1;
}
// csharpStats(reset = false): table { ticks, bridgeCalls, managedCalls, managedMs, slowCalls, hangs, lastDump, slowest = [{name, calls, totalMs, maxMs}] }.
void slot(const char* key) { sq_pushstring(vm, key, -1); }
SQInteger stats_script(HSQUIRRELVM) {
    const auto stats = devtools::snapshot();
    sq_newtable(vm);
    slot("ticks"); sq_pushinteger(vm, static_cast<SQInteger>(stats.ticks)); sq_newslot(vm, -3, SQFalse);
    slot("bridgeCalls"); sq_pushinteger(vm, static_cast<SQInteger>(stats.bridge_calls)); sq_newslot(vm, -3, SQFalse);
    slot("managedCalls"); sq_pushinteger(vm, static_cast<SQInteger>(stats.managed_calls)); sq_newslot(vm, -3, SQFalse);
    slot("managedMs"); sq_pushfloat(vm, static_cast<SQFloat>(stats.managed_ms)); sq_newslot(vm, -3, SQFalse);
    slot("slowCalls"); sq_pushinteger(vm, static_cast<SQInteger>(stats.slow_calls)); sq_newslot(vm, -3, SQFalse);
    slot("hangs"); sq_pushinteger(vm, static_cast<SQInteger>(stats.hangs)); sq_newslot(vm, -3, SQFalse);
    slot("lastDump"); if (stats.last_dump.empty()) sq_pushnull(vm); else sq_pushstring(vm, stats.last_dump.c_str(), -1); sq_newslot(vm, -3, SQFalse);
    slot("slowest"); sq_newarray(vm, 0);
    for (const auto& entry : stats.slowest) {
        sq_newtable(vm);
        auto name = squirrel_text(entry.label);
        slot("name"); sq_pushstring(vm, name.c_str(), -1); sq_newslot(vm, -3, SQFalse);
        slot("calls"); sq_pushinteger(vm, static_cast<SQInteger>(entry.calls)); sq_newslot(vm, -3, SQFalse);
        slot("totalMs"); sq_pushfloat(vm, static_cast<SQFloat>(entry.total_ms)); sq_newslot(vm, -3, SQFalse);
        slot("maxMs"); sq_pushfloat(vm, static_cast<SQFloat>(entry.max_ms)); sq_newslot(vm, -3, SQFalse);
        sq_arrayappend(vm, -2);
    }
    sq_newslot(vm, -3, SQFalse);
    SQBool reset{};
    if (sq_gettop(vm) >= 3 && SQ_SUCCEEDED(sq_getbool(vm, 2, &reset)) && reset) devtools::reset_stats();
    return 1;
}
// csharpReload(): restart the gamemode from disk at the end of the current server tick.
SQInteger reload_script(HSQUIRRELVM) {
    if (started.assembly.empty()) return sq_throwerror(vm, "csharpStart was not called.");
    reload_pending = true;
    sq_pushbool(vm, SQTrue); return 1;
}
void bind(const char* name, SQFUNCTION function) {
    Stack stack;
    sq_pushroottable(vm); sq_pushstring(vm, name, -1);
    sq_newclosure(vm, function, 0); require(sq_newslot(vm, -3, SQFalse));
}
}

extern "C" SQRESULT SQRAT_API sqmodule_load(HSQUIRRELVM squirrel_vm, HSQAPI api) {
    if (vm) return SQ_ERROR; // one VM per module instance
    SqModule::Initialize(squirrel_vm, api);
    vm = squirrel_vm; owner = std::this_thread::get_id();
    try {
        bind("csharpStart", start_script); bind("csharpStop", stop_script); bind("csharpReload", reload_script);
        bind("csharpDiagnostics", diagnostics_script); bind("csharpDump", dump_script);
        bind("csharpCall", export_call); bind("csharpWatchdog", watchdog_script); bind("csharpStats", stats_script);
        return SQ_OK;
    } catch (const std::exception& error) { log_text(error.what()); vm = nullptr; return SQ_ERROR; }
}
extern "C" SQRESULT SQRAT_API sqmodule_unload(HSQUIRRELVM, HSQAPI) {
    try {
        stop();
        if (managed.control) managed.control(1);
        unregister_tick();
        devtools::stop();
        if (!handlers.empty() || live_functions != 0) return SQ_ERROR; // native closures can outlive managed code
        // Root closures also contain native function pointers. Remove before unloading.
        Stack stack;
        sq_pushroottable(vm);
        for (auto name : {"csharpStart", "csharpStop", "csharpReload", "csharpDiagnostics", "csharpDump", "csharpCall", "csharpWatchdog", "csharpStats"}) {
            sq_pushstring(vm, name, -1); require(sq_deleteslot(vm, -2, SQFalse));
        }
    } catch (...) { return SQ_ERROR; }
    vm = nullptr;
    return SQ_OK;
}
