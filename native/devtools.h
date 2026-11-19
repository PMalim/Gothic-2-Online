#pragma once
#include <cstdint>
#include <filesystem>
#include <string>
#include <vector>

namespace devtools {

struct Settings {
    int32_t slow_ms = 100;
    int32_t hang_ms = 10000;
    bool dump_on_hang = true;
};

struct LabelStats { std::string label; uint64_t calls; double total_ms; double max_ms; };
struct Stats {
    uint64_t ticks;
    uint64_t bridge_calls;
    uint64_t managed_calls;
    double managed_ms;
    uint64_t slow_calls;
    uint64_t hangs;
    std::string last_dump;
    std::vector<LabelStats> slowest;
};

void configure(const Settings& settings);
Settings settings();
void start(const std::filesystem::path& dotnet_root);
void stop();
void reset_stats();
Stats snapshot();
void count_bridge_call() noexcept;
void count_tick() noexcept;
std::vector<std::string> take_messages();
bool debugger_present() noexcept;
int64_t current_thread_id() noexcept;
std::string write_dump(const std::filesystem::path& path);

class ManagedCall {
public:
    explicit ManagedCall(std::string label);
    ~ManagedCall();
    ManagedCall(const ManagedCall&) = delete;
    ManagedCall& operator=(const ManagedCall&) = delete;
    std::string finish();
private:
    std::string label_;
    int64_t started_ns_;
    bool outermost_;
    bool finished_ = false;
};

}
