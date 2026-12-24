#pragma once
#include <cstdint>
// cdecl is the only (default) calling convention on x64 Linux; keep the Windows x86 annotation portable.
#if !defined(_WIN32) && !defined(__cdecl)
#define __cdecl
#endif

// All callbacks use cdecl. Text crossing this ABI is UTF-8, with explicit lengths
// for values and a trailing zero for names / paths. The VM itself uses CP1250.
enum class Kind : int32_t { Null, Bool, Integer, Float, String, Array, Table, Object, Blob, Function };
struct alignas(8) Value {
    Kind kind{};
    int32_t length{};
    int64_t integer{};
    double number{};
    void* data{};
};
static_assert(sizeof(Value) == 32);
enum class Operation : int32_t { Call, Get, Set, Constant, Binding, Identity, CallValue, Compile, BlobBytes, GetClass, Entries, TypeInfo, Batch, Snapshot, HasFunction };
enum class SnapshotKind : int64_t { Characters, Npcs };
enum SnapshotFlags : int32_t { HasPosition = 1, HasHealth = 2, Spawned = 4, Dead = 8 };
// The caller supplies entity_id in each row. C++ fills the remaining fields in place.
struct SnapshotRow {
    int32_t entity_id;
    int32_t flags;
    int32_t health;
    int32_t max_health;
    int32_t mode_or_virtual_world;
    int32_t host;
    int32_t pending_actions;
    int32_t world_index;
    float x, y, z;
};
static_assert(sizeof(SnapshotRow) == 44);
struct NativeApi {
    int32_t size;
    int32_t version;
    int32_t (__cdecl *invoke)(Operation, int64_t, const char*, const Value*, int32_t, Value*);
    void (__cdecl *free_value)(Value*);
    int32_t (__cdecl *reference)(int64_t, int32_t);
    // event, token, priority, argument shape (index into api_event_shapes or -1)
    int32_t (__cdecl *subscribe)(const char*, int64_t, int32_t, int32_t);
    int32_t (__cdecl *unsubscribe)(int64_t);
    void (__cdecl *log)(const char*);
    // token, entity ids, id count, throttle ms (ABI 4): native-side event filter for one subscription group.
    int32_t (__cdecl *set_filter)(int64_t, const int64_t*, int32_t, int32_t);
};
struct ManagedApi {
    int32_t size;
    int32_t version;
    int32_t (__cdecl *dispatch)(int64_t, const Value*, int32_t);
    void (__cdecl *stop)();
    int32_t (__cdecl *invoke_function)(int64_t, const Value*, int32_t, Value**);
    void (__cdecl *free_function_result)(Value*);
    int32_t (__cdecl *reference_function)(int64_t, int32_t);
    // control(0) polls for a pending hot reload (1 = reload now), control(1) stops file watching,
    // control(2) logs a diagnostics snapshot, control(3) writes a memory dump.
    int32_t (__cdecl *control)(int32_t);
};
// flags: 1 = watch the gamemode files for hot reload, 2 = this start is a hot reload.
enum : int32_t { StartWatch = 1, StartReload = 2 };
using InitializeManaged = int32_t (__cdecl *)(const NativeApi*, ManagedApi*, const char*, const char*, int32_t);
