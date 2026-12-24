#include "runtime.h"
#include <nethost.h>
#include <hostfxr.h>
#include <coreclr_delegates.h>
#include <stdexcept>
#include <string>
#include <vector>
#ifdef _WIN32
#include <Windows.h>
#define HOST_TEXT(text) L##text
#else
#include <dlfcn.h>
#define HOST_TEXT(text) text
#endif

namespace {
#ifdef _WIN32
constexpr auto nethost_name = L"nethost.dll";
void* open_library(const std::filesystem::path& path, bool next_to_module) {
    return next_to_module ? LoadLibraryExW(path.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS)
                          : LoadLibraryW(path.c_str());
}
void* symbol(void* library, const char* name) { return reinterpret_cast<void*>(GetProcAddress(static_cast<HMODULE>(library), name)); }
#else
constexpr auto nethost_name = "libnethost.so";
void* open_library(const std::filesystem::path& path, bool) { return dlopen(path.c_str(), RTLD_NOW | RTLD_LOCAL); }
void* symbol(void* library, const char* name) { return dlsym(library, name); }
#endif
}

// <root>/host/fxr/<version>/hostfxr -> <root>
static std::filesystem::path& fxr_path() { static std::filesystem::path path; return path; }
std::filesystem::path dotnet_root() { return fxr_path().empty() ? std::filesystem::path() : fxr_path().parent_path().parent_path().parent_path().parent_path(); }

InitializeManaged load_managed_host(const std::filesystem::path& directory) {
    // Keep hostfxr loaded for the process lifetime, as required by CoreCLR.
    static InitializeManaged initialize{};
    if (initialize) return initialize;
    static void* nethost = open_library(directory / nethost_name, true);
    if (!nethost) throw std::runtime_error("Cannot load " + (directory / nethost_name).string() + " next to the C# module.");
    auto find_hostfxr = reinterpret_cast<decltype(&get_hostfxr_path)>(symbol(nethost, "get_hostfxr_path"));
    if (!find_hostfxr) throw std::runtime_error("Cannot find nethost.get_hostfxr_path.");
    std::vector<char_t> path(1024);
    size_t length = path.size();
    int rc = find_hostfxr(path.data(), &length, nullptr);
    if (rc != 0 && length > path.size()) {
        path.resize(length);
        rc = find_hostfxr(path.data(), &length, nullptr);
    }
    if (rc != 0) throw std::runtime_error("Cannot find hostfxr. Install .NET 10 Runtime matching the server architecture.");
    fxr_path() = std::filesystem::path(path.data());
    static void* fxr = open_library(fxr_path(), false);
    if (!fxr) throw std::runtime_error("Cannot load hostfxr.");
    auto init = reinterpret_cast<hostfxr_initialize_for_runtime_config_fn>(symbol(fxr, "hostfxr_initialize_for_runtime_config"));
    auto delegate = reinterpret_cast<hostfxr_get_runtime_delegate_fn>(symbol(fxr, "hostfxr_get_runtime_delegate"));
    auto close = reinterpret_cast<hostfxr_close_fn>(symbol(fxr, "hostfxr_close"));
    if (!init || !delegate || !close) throw std::runtime_error("Incomplete hostfxr API.");
    const auto host_dir = directory / "csharp";
    const auto config = host_dir / "GothicOnline.Hosting.runtimeconfig.json";
    hostfxr_handle context{};
    rc = init(config.c_str(), nullptr, &context);
    if (rc < 0 || !context) throw std::runtime_error("Cannot initialize .NET from " + config.string());
    void* loader{};
    rc = delegate(context, hdt_load_assembly_and_get_function_pointer, &loader);
    close(context);
    if (rc < 0 || !loader) throw std::runtime_error("Cannot obtain the managed assembly loader.");
    const auto assembly = host_dir / "GothicOnline.Hosting.dll";
    void* entry{};
    rc = reinterpret_cast<load_assembly_and_get_function_pointer_fn>(loader)(
        assembly.c_str(), HOST_TEXT("GothicOnline.Hosting.EntryPoint, GothicOnline.Hosting"), HOST_TEXT("Initialize"),
        UNMANAGEDCALLERSONLY_METHOD, nullptr, &entry);
    if (rc != 0 || !entry) throw std::runtime_error("Cannot load GothicOnline.Hosting.EntryPoint.Initialize.");
    initialize = reinterpret_cast<InitializeManaged>(entry);
    return initialize;
}
