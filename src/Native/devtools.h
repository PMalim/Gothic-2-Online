#pragma once
#include <cstdint>
#include <filesystem>
#include <string>
#include <vector>

// Development tools of the native module: a watchdog thread for hung/slow C# calls and per-call statistics.
// Everything here works even when the game thread is stuck inside C#, which managed code cannot do itself.
namespace devtools {

struct Settings {
    int32_t slow_ms = 100;      // log a C# call (event, callback, csharpCall) slower than this; 0 = off
    int32_t hang_ms = 10000;    // watchdog: report a C# call still running after this; 0 = off
    bool dump_on_hang = true;   // write a full memory dump on a hang (stack of the stuck game thread)
};

struct LabelStats { std::string label; uint64_t calls; double total_ms; double max_ms; };
struct Stats {
    uint64_t ticks;
    uint64_t bridge_calls;      // C# -> native invocations (Server.Invoke)
    uint64_t managed_calls;     // native -> C# entries (events, callbacks, csharpCall)
    double managed_ms;          // time spent in C#, outermost calls only
    uint64_t slow_calls;
    uint64_t hangs;
    std::string last_dump;
    std::vector<LabelStats> slowest; // by max duration, up to 10
};

void configure(const Settings& settings);
Settings settings();
// Starts/stops the watchdog thread. dotnet_root locates createdump on Linux.
void start(const std::filesystem::path& dotnet_root);
void stop();
void reset_stats();
Stats snapshot();
void count_bridge_call() noexcept;
void count_tick() noexcept;
// Messages produced off the game thread (watchdog), to be printed by the game thread.
std::vector<std::string> take_messages();
bool debugger_present() noexcept;
int64_t current_thread_id() noexcept;
// Full memory dump of this process (Windows: MiniDumpWriteDump, Linux: createdump). Returns the path or throws.
std::string write_dump(const std::filesystem::path& path);

// Measures one native -> C# call. Nested calls are timed for statistics, but only the outermost is watched.
class ManagedCall {
public:
    explicit ManagedCall(std::string label);
    ~ManagedCall();
    ManagedCall(const ManagedCall&) = delete;
    ManagedCall& operator=(const ManagedCall&) = delete;
    // Slow-call warning to log on the game thread, if any (call after the C# code returned).
    std::string finish();
private:
    std::string label_;
    int64_t started_ns_;
    bool outermost_;
    bool finished_ = false;
};

}
