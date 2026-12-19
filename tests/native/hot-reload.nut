// Hot reload of the C# gamemode without restarting the server (HotReloadGamemode.cs).
handlers <- {}; starts <- 0; stops <- 0; lastWasReload <- null; clock <- 0;
function check(value, message) { if (!value) throw message; }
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
unloadedChecks <- [];
function started(isReload, previousUnloaded) { starts++; lastWasReload = isReload; unloadedChecks.append(previousUnloaded); }
function stopped() { stops++; }
function assemblyFile() { return assemblyPath; }
failNextStart <- false;
function failStart() { local result = failNextStart; failNextStart = false; return result; }

check(csharpStart(assemblyPath, "BridgeTests.HotReloadGamemode", 1250, true), "Hot reload start failed.");
check(starts == 1 && lastWasReload == false, "First start must not be a reload.");
local messageHandlers = count("onPlayerMessage"), tickHandlers = count("onTick");

// 1. Manual: csharpReload() restarts at the end of the current tick.
check(csharpReload(), "csharpReload failed.");
check(starts == 1, "Reload must wait for the tick.");
clock += 50; emit("onTick");
check(stops == 1 && starts == 2 && lastWasReload == true, "csharpReload did not restart the gamemode.");
check(count("onPlayerMessage") == messageHandlers && count("onTick") == tickHandlers, "Reload leaked or lost event handlers.");

// 2. From C#: Server.RequestReload() (e.g. an admin command).
emit("requestReload");
clock += 50; emit("onTick");
check(stops == 2 && starts == 3, "Server.RequestReload did not restart the gamemode.");

// 3. File watcher: a changed DLL reloads after 500 ms of quiet (real time).
emit("touchAssembly");
for (local i = 0; i < 20000000 && starts == 3; i++) emit("onTick");
check(stops == 3 && starts == 4, "The file watcher did not reload the changed gamemode.");

// 4. A candidate that fails after registering handlers is replaced by the last working package.
failNextStart = true;
check(csharpReload(), "Could not request the failing reload.");
clock += 50; emit("onTick");
check(starts == 5 && stops == 5 && lastWasReload == true, "Failed reload did not restore the last working gamemode.");
check(count("onPlayerMessage") == messageHandlers && count("onTick") == tickHandlers, "Rollback leaked or lost event handlers.");
emit("requestReload");
clock += 50; emit("onTick");
check(starts == 6 && stops == 6, "A new version could not be loaded after rollback.");

csharpStop();
check(stops == 7, "csharpStop did not stop the gamemode.");
// The host verifies after each reload that the previous load context was collected (no leak).
check(unloadedChecks[0] == null, "First start must not report a previous version.");
for (local i = 1; i < unloadedChecks.len(); i++) check(unloadedChecks[i] == true, "Reload " + i + ": the previous gamemode version was not unloaded (leak).");
foreach (name, entries in handlers) check(entries.len() == 0, "Leaked handler after csharpStop: " + name);
print("PASS: hot reload via csharpReload, Server.RequestReload and file watcher; DLL unlocked; handlers restored.\n");
