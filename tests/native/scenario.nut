handlers <- {};
records <- [];
posted <- false;
cancelled <- false;

function addEventHandler(name, callback, priority = 9999) {
    if (name == "invalidEvent") return false;
    if (!(name in handlers)) handlers[name] <- [];
    handlers[name].append({ callback = callback, priority = priority });
    return true;
}
function removeEventHandler(name, callback) {
    if (!(name in handlers)) return false;
    foreach (index, entry in handlers[name]) {
        if (entry.callback == callback) { handlers[name].remove(index); return true; }
    }
    return false;
}
function emit(name, ...) {
    if (!(name in handlers)) return;
    local snapshot = clone handlers[name];
    snapshot.sort(function(a, b) { return a.priority <=> b.priority; });
    local args = [getroottable()]; args.extend(vargv);
    foreach (entry in snapshot) entry.callback.acall(args);
}
function check(condition, message) { if (!condition) throw message; }
function bridgeEcho(value) { return value; }
function getTickCount() { return 0; }
function getMaxSlots() { return 16; }
function bridgeRecord(value) { records.append(value); }
function bridgePosted() { posted = true; }
function cancelEvent() { cancelled = true; }
class Probe {
    value = 0;
    constructor(initial) { value = initial; }
    function add(amount) { value += amount; return value; }
}
getconsttable().BRIDGE_CONST <- 42;

local failed = false;
try { csharpStart(assemblyPath + ".missing", "BridgeTests.TestGamemode"); }
catch (error) { failed = true; }
check(failed, "Missing assembly should fail.");
check(handlers.onTick.len() == 0, "Failed start leaked tick handler.");
failed = false;
try { csharpStart(assemblyPath, "BridgeTests.FailingGamemode"); }
catch (error) { failed = true; }
check(failed, "Throwing Start should fail.");
check(handlers.failureEvent.len() == 0, "Failed Start leaked event handler.");

for (local run = 0; run < 2; run++) {
    posted = false; cancelled = false;
    check(csharpStart(assemblyPath, "BridgeTests.TestGamemode"), "Start failed.");
    failed = false;
    try { csharpStart(assemblyPath, "BridgeTests.TestGamemode"); } catch (error) { failed = true; }
    check(failed, "Duplicate start should fail.");
    emit("onInit"); emit("onTick");
    check(posted, "Background Post did not run on tick.");
    emit("bridgeTestEvent", 17, "payload");
    check(records[records.len() - 1] == "event", "Event dispatch failed.");
    emit("onPlayerCommand", 5, "test", "params");
    check(cancelled, "Synchronous event cancellation failed.");
    emit("removedEvent");
    csharpStop(); csharpStop();
    check(records[records.len() - 1] == "stop", "Stop callback failed.");
    foreach (name, entries in handlers) check(entries.len() == 0, "Leaked native event handler: " + name);
}

// Execute the shipped example against the documented server function signatures.
messages <- [];
health <- 20;
function getPlayerName(playerId) { check(playerId == 5, "Wrong player id."); return "Tester"; }
function getPlayerMaxHealth(playerId) { return 100; }
function setPlayerHealth(playerId, value) { check(playerId == 5, "Wrong heal id."); health = value; }
function sendMessageToPlayer(playerId, r, g, b, text) {
    check(playerId == 5, "Wrong message id."); messages.append(text);
}
check(csharpStart(samplePath, "HelloGothic.Gamemode"), "Sample start failed.");
emit("onInit"); emit("onPlayerJoin", 5);
emit("onPlayerCommand", 5, "/cs", "");
emit("onPlayerCommand", 5, "/heal", "");
check(messages.len() == 2, "Sample commands did not send their messages.");
check(health == 100, "Sample heal did not update health.");
csharpStop();
foreach (name, entries in handlers) check(entries.len() == 0, "Sample leaked event handler: " + name);
