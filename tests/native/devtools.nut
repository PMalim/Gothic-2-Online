// Native development tools: watchdog + statistics, csharpCall, native event filters (DevToolsGamemode.cs).
handlers <- {}; marks <- {}; clock <- 0;
health <- { [0] = 100, [1] = 100 }; mana <- { [0] = 0, [1] = 0 };
function check(value, message) { if (!value) throw message; }
function mark(name) { marks[name] <- true; }
function addEventHandler(name, callback, priority = 9999) {
    if (!(name in handlers)) handlers[name] <- [];
    handlers[name].append({ callback = callback, priority = priority }); return true;
}
function removeEventHandler(name, callback) {
    if (!(name in handlers)) return false;
    foreach (i, entry in handlers[name]) if (entry.callback == callback) { handlers[name].remove(i); return true; }
    return false;
}
function emit(name, ...) {
    if (!(name in handlers)) return;
    local snapshot = clone handlers[name];
    snapshot.sort(function(a, b) { return a.priority <=> b.priority; });
    local args = [getroottable()]; args.extend(vargv);
    foreach (entry in snapshot) entry.callback.acall(args);
}
function count(name) { return name in handlers ? handlers[name].len() : 0; }
function getTickCount() { return clock; }
function getMaxSlots() { return 16; }
function isPlayerConnected(id) { return id == 0 || id == 1; }
function getPlayerHealth(id) { return health[id]; }
function setPlayerHealth(id, value) { health[id] = value; }
function getPlayerMana(id) { return mana[id]; }
function setPlayerMana(id, value) { mana[id] = value; }
function noop() {}
class Vec3 { x = 0.0; y = 0.0; z = 0.0; constructor(a = 0.0, b = 0.0, c = 0.0) { x = a; y = b; z = c; } }

check(csharpStart(assemblyPath, "BridgeTests.DevToolsGamemode"), "DevTools start failed.");
check("started" in marks, "Start assertions failed.");

// --- 1. Watchdog and statistics ---
check(csharpWatchdog(30, 300, true), "csharpWatchdog failed.");
csharpStats(true); // reset
emit("slowHandler");
local stats = csharpStats();
check(stats.slowCalls == 1 && stats.managedCalls >= 1, "Slow C# call was not detected (" + stats.slowCalls + ").");
local slow = null; foreach (entry in stats.slowest) if (entry.name == "slowHandler") slow = entry;
check(slow != null && slow.maxMs >= 50.0 && slow.calls == 1, "Per-event statistics are missing.");
emit("hangHandler"); // the watchdog thread reports it while it is still running
// The dump is written by the watchdog thread and may still be in progress when the handler returns.
for (local i = 0; i < 5000000 && csharpStats().lastDump == null; i++) {}
stats = csharpStats();
check(stats.hangs == 1 && stats.lastDump != null, "Watchdog did not report the hang with a dump.");
emit("checkDump", stats.lastDump);
check("dump" in marks, "Watchdog dump was not written.");
csharpWatchdog(100, 10000, true);

// --- 2. csharpCall ---
check(csharpCall("add", 2, 3) == 5 && csharpCall("add", 2) == 12, "csharpCall with/without default argument.");
check(csharpCall("health", 1) == 100, "csharpCall with a Player argument.");
local result = csharpCall("describe", 1, Vec3(3.0, 4.0, 0.0));
check(result.id == 1 && result.distance == 5.0 && result.tags.len() == 2 && result.tags[1] == "b", "csharpCall table/array result.");
local errors = [];
foreach (call in [@() csharpCall("fail"), @() csharpCall("missing"), @() csharpCall("add", "x"), @() csharpCall("health", 7)])
    try { call(); errors.append(null); } catch (error) { errors.append(error); }
check(errors[0] != null && errors[0].find("boom from C#") != null, "Exception message was not passed to Squirrel: " + errors[0]);
check(errors[1] != null && errors[1].find("Available: add, describe, fail, health") != null, "Unknown export did not list exports: " + errors[1]);
check(errors[2] != null && errors[2].find("argument 'a'") != null, "Wrong argument type was not reported: " + errors[2]);
check(errors[3] != null && errors[3].find("not connected") != null, "Missing player was not reported: " + errors[3]);

// --- 3. Native event filters ---
local handlersBefore = count("onPlayerChangeHealth");
csharpStats(true);
foreach (id in [0, 1, 0, 1, 0]) emit("onPlayerChangeHealth", id, 100, 90);
for (local i = 0; i < 5; i++) { clock += 50; emit("onTick"); }
stats = csharpStats();
emit("checkFilters");
check("filters" in marks, "Filtered event counts are wrong.");
check(handlersBefore == 2, "Two different filters should use two native handlers (" + handlersBefore + ").");

csharpStop();
foreach (name, entries in handlers) check(entries.len() == 0, "Leaked handler: " + name);
print("PASS: watchdog (slow call, hang + dump), statistics, csharpCall exports, native event filters.\n");
