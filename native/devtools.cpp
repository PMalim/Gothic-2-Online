#include "devtools.h"
#include <algorithm>
#include <atomic>
#include <chrono>
#include <condition_variable>
#include <cstdio>
#include <ctime>
#include <fstream>
#include <mutex>
#include <stdexcept>
#include <thread>
#include <unordered_map>
#include <utility>
#ifdef _WIN32
#include <Windows.h>
#include <DbgHelp.h>
#pragma comment(lib, "Dbghelp.lib")
#else
#include <spawn.h>
#include <sys/syscall.h>
#include <sys/wait.h>
#include <unistd.h>
extern char** environ;
#endif

namespace devtools {
namespace {
std::mutex mutex;                 // guards settings, watched label, messages, last dump
Settings current;
std::atomic<int64_t> watch_started{0};
std::string watch_label;
bool watch_reported = false;
std::atomic<int64_t> game_thread{0};
int depth = 0;                    // game thread only
std::vector<std::string> messages;
std::filesystem::path dotnet;
std::string last_dump;

// Statistics: game thread only, except the atomics.
std::atomic<uint64_t> bridge_calls{0};
std::atomic<uint64_t> hangs{0};
uint64_t ticks = 0, managed_calls = 0, slow_calls = 0;
double managed_ms = 0;
struct Aggregate { uint64_t calls = 0; double total_ms = 0, max_ms = 0; int64_t last_warning_ns = 0; };
std::unordered_map<std::string, Aggregate> labels;

std::thread watchdog;
std::condition_variable wake;
bool running = false;

int64_t now_ns() {
    return std::chrono::duration_cast<std::chrono::nanoseconds>(std::chrono::steady_clock::now().time_since_epoch()).count();
}
std::string timestamp(const char* format) {
    std::time_t now = std::time(nullptr);
    std::tm local{};
#ifdef _WIN32
    localtime_s(&local, &now);
#else
    localtime_r(&now, &local);
#endif
    char text[64]{};
    std::strftime(text, sizeof(text), format, &local);
    return text;
}
std::string format_ms(double ms) {
    char text[32]{};
    std::snprintf(text, sizeof(text), "%.1f", ms);
    return text;
}
// Watchdog output must not touch Squirrel (the game thread owns the VM): stderr + logs/csharp-watchdog.log,
// plus a copy queued for the game thread's log once it runs again.
void report(const std::string& message) {
    std::string line = "[" + timestamp("%Y-%m-%d %H:%M:%S") + "] " + message;
    std::fprintf(stderr, "[C#] %s\n", line.c_str());
    std::fflush(stderr);
    try {
        std::filesystem::create_directories("logs");
        std::ofstream("logs/csharp-watchdog.log", std::ios::app) << line << '\n';
    } catch (...) {}
    std::lock_guard lock(mutex);
    messages.push_back(message);
}

void watch() {
    std::unique_lock lock(mutex);
    while (running) {
        wake.wait_for(lock, std::chrono::milliseconds(100));
        if (!running) break;
        const int64_t started = watch_started.load();
        if (current.hang_ms <= 0 || started == 0 || watch_reported) continue;
        const int64_t elapsed_ms = (now_ns() - started) / 1'000'000;
        if (elapsed_ms < current.hang_ms) continue;
        watch_reported = true;
        if (debugger_present()) continue; // paused at a breakpoint is not a hang
        const std::string label = watch_label;
        const bool dump = current.dump_on_hang;
        lock.unlock();
        hangs.fetch_add(1);
        std::string message = "Watchdog: C# call '" + label + "' has been running for " + format_ms(elapsed_ms / 1000.0) +
            " s on the game thread (TID " + std::to_string(game_thread.load()) + "). The server is not processing ticks.";
        if (dump) {
            try {
                auto path = write_dump(std::filesystem::path("dumps") / ("hang-" + timestamp("%Y%m%d-%H%M%S") + ".dmp"));
                message += " Memory dump: " + path + " (open it in Visual Studio; the game thread shows where C# is stuck).";
                std::lock_guard dump_lock(mutex);
                last_dump = path;
            } catch (const std::exception& error) { message += std::string(" Dump failed: ") + error.what(); }
        }
        report(message);
        lock.lock();
    }
}
}

void configure(const Settings& settings) { std::lock_guard lock(mutex); current = settings; }
Settings settings() { std::lock_guard lock(mutex); return current; }

void start(const std::filesystem::path& dotnet_root) {
    std::lock_guard lock(mutex);
    dotnet = dotnet_root;
    game_thread = current_thread_id();
    if (running) return;
    running = true;
    watchdog = std::thread(watch);
}
void stop() {
    {
        std::lock_guard lock(mutex);
        if (!running) return;
        running = false;
    }
    wake.notify_all();
    if (watchdog.joinable()) watchdog.join();
    watch_started = 0;
}

void reset_stats() {
    ticks = managed_calls = slow_calls = 0;
    managed_ms = 0;
    bridge_calls = 0; hangs = 0;
    labels.clear();
}
Stats snapshot() {
    Stats stats{ticks, bridge_calls.load(), managed_calls, managed_ms, slow_calls, hangs.load(), {}, {}};
    { std::lock_guard lock(mutex); stats.last_dump = last_dump; }
    for (const auto& [label, aggregate] : labels) stats.slowest.push_back({label, aggregate.calls, aggregate.total_ms, aggregate.max_ms});
    std::sort(stats.slowest.begin(), stats.slowest.end(), [](const auto& a, const auto& b) { return a.max_ms > b.max_ms; });
    if (stats.slowest.size() > 10) stats.slowest.resize(10);
    return stats;
}
void count_bridge_call() noexcept { bridge_calls.fetch_add(1, std::memory_order_relaxed); }
void count_tick() noexcept { ++ticks; }
std::vector<std::string> take_messages() {
    std::lock_guard lock(mutex);
    return std::exchange(messages, {});
}

bool debugger_present() noexcept {
#ifdef _WIN32
    return IsDebuggerPresent() != 0;
#else
    std::ifstream status("/proc/self/status");
    std::string line;
    while (std::getline(status, line))
        if (line.rfind("TracerPid:", 0) == 0) return std::stoi(line.substr(10)) != 0;
    return false;
#endif
}
int64_t current_thread_id() noexcept {
#ifdef _WIN32
    return static_cast<int64_t>(GetCurrentThreadId());
#else
    return static_cast<int64_t>(syscall(SYS_gettid));
#endif
}

std::string write_dump(const std::filesystem::path& requested) {
    auto path = std::filesystem::absolute(requested);
    std::filesystem::create_directories(path.parent_path());
#ifdef _WIN32
    HANDLE file = CreateFileW(path.c_str(), GENERIC_READ | GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) throw std::runtime_error("cannot create " + path.string());
    const auto type = static_cast<MINIDUMP_TYPE>(MiniDumpWithFullMemory | MiniDumpWithHandleData | MiniDumpWithFullMemoryInfo |
                                                 MiniDumpWithThreadInfo | MiniDumpIgnoreInaccessibleMemory);
    BOOL ok = MiniDumpWriteDump(GetCurrentProcess(), GetCurrentProcessId(), file, type, nullptr, nullptr, nullptr);
    DWORD error = GetLastError();
    CloseHandle(file);
    if (!ok) throw std::runtime_error("MiniDumpWriteDump failed (Win32 error " + std::to_string(error) + ")");
#else
    // createdump ships with the .NET runtime: <dotnet>/shared/Microsoft.NETCore.App/<version>/createdump.
    std::filesystem::path tool;
    std::error_code ignored;
    for (const auto& entry : std::filesystem::directory_iterator(dotnet / "shared" / "Microsoft.NETCore.App", ignored))
        if (std::filesystem::exists(entry.path() / "createdump") && (tool.empty() || entry.path() / "createdump" > tool)) tool = entry.path() / "createdump";
    if (tool.empty()) throw std::runtime_error("createdump not found under " + dotnet.string());
    std::string pid = std::to_string(getpid()), target = path.string(), program = tool.string();
    char full[] = "--full", file_flag[] = "-f";
    char* argv[] = {program.data(), full, file_flag, target.data(), pid.data(), nullptr};
    pid_t child{};
    if (posix_spawn(&child, program.c_str(), nullptr, nullptr, argv, environ) != 0) throw std::runtime_error("cannot start createdump");
    int status = 0;
    waitpid(child, &status, 0);
    if (!WIFEXITED(status) || WEXITSTATUS(status) != 0 || !std::filesystem::exists(path)) throw std::runtime_error("createdump failed");
#endif
    return path.string();
}

ManagedCall::ManagedCall(std::string label) : label_(std::move(label)), started_ns_(now_ns()), outermost_(depth++ == 0) {
    if (!outermost_) return;
    std::lock_guard lock(mutex);
    watch_label = label_;
    watch_reported = false;
    watch_started = started_ns_;
}
ManagedCall::~ManagedCall() { finish(); }
std::string ManagedCall::finish() {
    if (finished_) return {};
    finished_ = true;
    --depth;
    const int64_t ended = now_ns();
    const double ms = static_cast<double>(ended - started_ns_) / 1e6;
    bool was_reported = false;
    if (outermost_) {
        watch_started = 0;
        managed_ms += ms;
        std::lock_guard lock(mutex);
        was_reported = watch_reported;
    }
    ++managed_calls;
    auto& aggregate = labels[label_];
    ++aggregate.calls;
    aggregate.total_ms += ms;
    aggregate.max_ms = std::max(aggregate.max_ms, ms);
    if (was_reported) return "Watchdog: C# call '" + label_ + "' finished after " + format_ms(ms / 1000) + " s.";
    const Settings settings = devtools::settings();
    if (settings.slow_ms <= 0 || ms < settings.slow_ms || debugger_present()) return {};
    ++slow_calls;
    // At most one warning per label every 5 s, so a slow handler in onTick does not flood the log.
    if (ended - aggregate.last_warning_ns < 5'000'000'000LL) return {};
    aggregate.last_warning_ns = ended;
    return "Slow C# call: '" + label_ + "' took " + format_ms(ms) + " ms (threshold " + std::to_string(settings.slow_ms) +
        " ms, max so far " + format_ms(aggregate.max_ms) + " ms in " + std::to_string(aggregate.calls) + " calls).";
}

}
