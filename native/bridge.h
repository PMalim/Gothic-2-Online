#pragma once
#include <cstdint>
#if !defined(_WIN32) && !defined(__cdecl)
#define __cdecl
#endif

enum class Kind : int32_t { Null, Bool, Integer, Float, String, Array, Table, Object, Blob, Function };
struct alignas(8) Value {
    Kind kind{};
    int32_t length{};
    int64_t integer{};
    double number{};
    void* data{};
};
static_assert(sizeof(Value) == 32);
enum class Operation : int32_t { Call, Get, Set, Constant, Binding, Identity, CallValue, Compile, BlobBytes, GetClass, Entries, TypeInfo, Batch };
struct NativeApi {
    int32_t size;
    int32_t version;
    int32_t (__cdecl *invoke)(Operation, int64_t, const char*, const Value*, int32_t, Value*);
    void (__cdecl *free_value)(Value*);
    int32_t (__cdecl *reference)(int64_t, int32_t);
    int32_t (__cdecl *subscribe)(const char*, int64_t, int32_t, int32_t);
    int32_t (__cdecl *unsubscribe)(int64_t);
    void (__cdecl *log)(const char*);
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
    int32_t (__cdecl *control)(int32_t);
};
enum : int32_t { StartWatch = 1, StartReload = 2 };
using InitializeManaged = int32_t (__cdecl *)(const NativeApi*, ManagedApi*, const char*, const char*, int32_t);
