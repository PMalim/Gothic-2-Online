#include <squirrel.h>
#include <sqmodule.h>
#include <sqstdblob.h>
#include <sqstdmath.h>
#include <cstdarg>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <sstream>
#include <string>
#ifdef _WIN32
#include <Windows.h>
#else
#include <dlfcn.h>
#endif

// Test host: a real Squirrel VM that loads the C# module like G2O does (sqmodule_load/unload),
// then runs a scenario script. Usage: bridge-tests <module> <assembly> <script.nut> <sample assembly>

void print(HSQUIRRELVM, const SQChar* format, ...) {
    va_list arguments; va_start(arguments, format); vprintf(format, arguments); va_end(arguments);
}

#ifdef _WIN32
using Arg = wchar_t*;
// Script paths are pushed into the VM in Windows-1250, like G2O on a Polish Windows server.
std::string vm_text(const wchar_t* text) {
    int count = WideCharToMultiByte(1250, 0, text, -1, nullptr, 0, nullptr, nullptr);
    std::string result(count, '\0');
    WideCharToMultiByte(1250, 0, text, -1, result.data(), count, nullptr, nullptr);
    result.pop_back(); return result;
}
void* open_module(const wchar_t* path) { return LoadLibraryW(path); }
void* find_symbol(void* module, const char* name) { return reinterpret_cast<void*>(GetProcAddress(static_cast<HMODULE>(module), name)); }
void close_module(void* module) { FreeLibrary(static_cast<HMODULE>(module)); }
unsigned long last_error() { return GetLastError(); }
#define TEST_MAIN int wmain(int argc, wchar_t** argv)
#else
using Arg = char*;
std::string vm_text(const char* text) { return text; } // test paths are ASCII on Linux
void* open_module(const char* path) { return dlopen(path, RTLD_NOW | RTLD_LOCAL); }
void* find_symbol(void* module, const char* name) { return dlsym(module, name); }
void close_module(void* module) { dlclose(module); }
unsigned long last_error() { const char* error = dlerror(); if (error) fprintf(stderr, "%s\n", error); return 0; }
#define TEST_MAIN int main(int argc, char** argv)
#endif

// includeScript(path[, environment]): compiles another script and runs it with the given "this" table
// (default: root table), so a test can load the real server/client .nut files of a gamemode.
SQInteger include_script(HSQUIRRELVM vm) {
    const SQChar* path{};
    if (SQ_FAILED(sq_getstring(vm, 2, &path))) return sq_throwerror(vm, "includeScript(path[, environment])");
    std::ifstream input{std::filesystem::path(path)};
    if (!input) return sq_throwerror(vm, "includeScript: cannot open the file");
    std::stringstream buffer; buffer << input.rdbuf(); std::string source = buffer.str();
    if (SQ_FAILED(sq_compilebuffer(vm, source.c_str(), static_cast<SQInteger>(source.size()), path, SQTrue))) return SQ_ERROR;
    if (sq_gettop(vm) >= 4) sq_push(vm, 3); else sq_pushroottable(vm); // stack: this, path, [environment], closure
    if (SQ_FAILED(sq_call(vm, 1, SQFalse, SQTrue))) return SQ_ERROR;
    sq_pop(vm, 1);
    return 0;
}

TEST_MAIN {
    if (argc != 5) return 2;
    void* module = open_module(argv[1]);
    if (!module) { fprintf(stderr, "Cannot load module: error %lu\n", last_error()); return 3; }
    using Entry = SQRESULT (*)(HSQUIRRELVM, HSQAPI);
    auto load = reinterpret_cast<Entry>(find_symbol(module, "sqmodule_load"));
    auto unload = reinterpret_cast<Entry>(find_symbol(module, "sqmodule_unload"));
    if (!load || !unload) return 4;
    HSQUIRRELVM vm = sq_open(1024);
    sq_setprintfunc(vm, print, print);
    sq_pushroottable(vm); sqstd_register_bloblib(vm); sqstd_register_mathlib(vm);
    sq_pushstring(vm, "includeScript", -1); sq_newclosure(vm, include_script, 0); sq_newslot(vm, -3, SQFalse);
    sq_pop(vm, 1);
    sq_api api{};
#define API(name) api.name = sq_##name
    API(getprintfunc); API(geterrorfunc); API(gettop); API(settop); API(getlasterror); API(tostring);
    API(getstring); API(getinteger); API(getbool); API(getfloat); API(gettype); API(getsize);
    API(push); API(pop); API(pushroottable); API(pushconsttable); API(pushinteger); API(pushfloat);
    API(pushstring); API(pushbool); API(pushnull); API(pushobject); API(newclosure); API(newslot);
    API(deleteslot); API(get); API(rawget); API(reseterror); API(set); API(call); API(newarray); API(arrayappend); API(newtable);
    API(getstackobj); API(addref); API(release); API(throwerror);
    API(newuserdata); API(getuserdata); API(setreleasehook); API(compilebuffer); API(getclass); API(instanceof); API(next); API(collectgarbage);
    api.createblob = sqstd_createblob; api.getblob = sqstd_getblob; api.getblobsize = sqstd_getblobsize;
#undef API
    if (SQ_FAILED(load(vm, &api))) return 5;
    sq_pushroottable(vm);
    sq_pushstring(vm, "assemblyPath", -1);
    auto path = vm_text(argv[2]); sq_pushstring(vm, path.c_str(), static_cast<SQInteger>(path.size()));
    sq_newslot(vm, -3, SQFalse); sq_pop(vm, 1);
    sq_pushroottable(vm); sq_pushstring(vm, "samplePath", -1);
    auto sample = vm_text(argv[4]); sq_pushstring(vm, sample.c_str(), static_cast<SQInteger>(sample.size()));
    sq_newslot(vm, -3, SQFalse); sq_pop(vm, 1);
    // sourceRoot: repository root (scripts live in <root>/tests/native), for includeScript.
    std::string root = std::filesystem::path(argv[3]).parent_path().parent_path().parent_path().generic_string();
    sq_pushroottable(vm); sq_pushstring(vm, "sourceRoot", -1); sq_pushstring(vm, root.c_str(), static_cast<SQInteger>(root.size()));
    sq_newslot(vm, -3, SQFalse); sq_pop(vm, 1);
    std::ifstream input{std::filesystem::path(argv[3])};
    std::stringstream buffer; buffer << input.rdbuf(); std::string source = buffer.str();
    int result = 0;
    if (!input || SQ_FAILED(sq_compilebuffer(vm, source.c_str(), static_cast<SQInteger>(source.size()), "integration", SQTrue))) result = 6;
    else {
        sq_pushroottable(vm);
        if (SQ_FAILED(sq_call(vm, 1, SQFalse, SQTrue))) {
            sq_getlasterror(vm); sq_tostring(vm, -1); const SQChar* message{}; sq_getstring(vm, -1, &message);
            fprintf(stderr, "Integration failed: %s\n", message ? message : "unknown"); result = 7;
        }
    }
    sq_settop(vm, 0);
    if (SQ_FAILED(unload(vm, &api))) result = 8;
    sq_pushroottable(vm); sq_pushstring(vm, "csharpStart", -1);
    if (SQ_SUCCEEDED(sq_get(vm, -2))) result = 9;
    sq_settop(vm, 0);
    sq_close(vm);
    close_module(module);
    if (!result) puts("PASS: real Squirrel VM -> native module -> .NET -> C# gamemode, restart and unload.");
    return result;
}
