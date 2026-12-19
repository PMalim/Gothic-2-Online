// Timers/async, attribute commands and the typed protocol (SdkFeaturesGamemode.cs).
// Enums of the generated client script are constants of that compilation unit, so this file uses their numbers.
handlers <- {}; marks <- {}; values <- {}; messages <- []; sentPackets <- []; clientPackets <- []; clock <- 0;
function check(value, message) { if (!value) throw message; }
function mark(name) { marks[name] <- true; }
function marked(name) { return name in marks; }
function setValue(name, value) { values[name] <- value; }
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
function tick(ms = 50) { clock += ms; emit("onTick"); }
function getTickCount() { return clock; }
function getMaxSlots() { return 16; }
function isPlayerConnected(id) { return id == 0 || id == 1; }
function getPlayerName(id) { return id == 0 ? "Admin" : "Bob"; }
function sendMessageToPlayer(id, r, g, b, text) { messages.append({ id = id, text = text }); }
function messageTo(id, text) { foreach (m in messages) if (m.id == id && m.text.find(text) != null) return true; return false; }
function cancelEvent() {}
foreach (name, value in { RELIABLE = 1, RELIABLE_ORDERED = 2, UNRELIABLE = 3, UNRELIABLE_SEQUENCED = 4, RELIABLE_SEQUENCED = 5,
    DISCONNECTED = 0, LOST_CONNECTION = 1, HAS_CRASHED = 2,
    WEAPONMODE_NONE = 80, WEAPONMODE_FIST = 81, WEAPONMODE_DAG = 82, WEAPONMODE_1HS = 83, WEAPONMODE_2HS = 84,
    WEAPONMODE_BOW = 85, WEAPONMODE_CBOW = 86, WEAPONMODE_MAG = 87, WEAPONMODE_MAX = 88 }) getconsttable()[name] <- value;

class Packet {
    values = null; offset = 0; bytesUsed = 7;
    constructor() { values = []; }
    function w(v) { values.append(v); } function r() { return values[offset++]; }
    function writeBool(v) { w(v); } function readBool() { return r(); }
    function writeInt8(v) { w(v); } function readInt8() { return r(); }
    function writeUInt8(v) { w(v); } function readUInt8() { return r(); }
    function writeInt16(v) { w(v); } function readInt16() { return r(); }
    function writeUInt16(v) { w(v); } function readUInt16() { return r(); }
    function writeInt32(v) { w(v); } function readInt32() { return r(); }
    function writeUInt32(v) { w(v); } function readUInt32() { return r(); }
    function writeFloat(v) { w(v.tofloat()); } function readFloat() { return r(); }
    function writeString(v) { w(v); } function readString() { return r(); }
    // Server: send(playerid, reliability); client: send(reliability).
    function send(a, b = null) { if (b == null) clientPackets.append(this); else sentPackets.append(this); }
    function sendToAll(reliability) { sentPackets.append(this); }
}

// The VM and the string fixture in this file both use UTF-8.
check(csharpStart(assemblyPath, "BridgeTests.SdkFeaturesGamemode", 65001), "SDK features start failed.");
check("started" in marks, "Start assertions failed.");
check(csharpDiagnostics(), "csharpDiagnostics() failed.");

// --- Timers and async (50 ms per tick) ---
tick(); check("nextTick" in marks, "NextTick did not resume on the next tick.");
tick(); check("after100" in marks, "After(100ms) did not fire.");
check(!("cancelled-fired" in marks), "A cancelled timer fired.");
tick(); tick(); tick(); check("delay" in marks, "Delay(200ms) did not complete.");
// Task.Run completes on the thread pool; its continuation must come back through the next ticks.
for (local i = 0; i < 2000000 && !("back-on-game-thread" in marks); i++) tick(0);
check("back-on-game-thread" in marks, "await did not resume on the game thread.");
check("delay-cancelled" in marks, "Cancelled Delay did not throw TaskCanceledException.");
tick(); tick();
// Every(50ms) fired at 50..250; at 300 the earlier-scheduled After(300) cancels it first.
check(values.everyCount == 5, "Every(50ms) ran " + values.everyCount + " times; expected 5.");

// --- Commands ---
emit("onPlayerCommand", 0, "/give", "1 itmw_schwert1 3");
emit("onPlayerCommand", 0, "/mode", "nope");
emit("onPlayerCommand", 0, "/help", "");
emit("onPlayerCommand", 0, "/explode", "");
check(messages.len() == 0, "A command emitted built-in player text without game-mode configuration.");
emit("configureCommands");
emit("onPlayerCommand", 0, "/give", "1 itmw_schwert1 3");
check(messageTo(0, "denied=give"), "Permission-protected command ran without a permission provider.");
emit("grant");
emit("onPlayerCommand", 0, "/give", "1 itmw_schwert1 3");
emit("onPlayerCommand", 0, "/mode", "OneHandedSword");
emit("checkCommands"); check("commands" in marks, "Command arguments were not parsed.");
emit("onPlayerCommand", 0, "/g", "bo itfo_apple");
emit("checkAlias"); check("alias" in marks, "Alias, nick prefix or default value failed.");
emit("onPlayerCommand", 1, "/give", "0 itmw_schwert1");
check(messageTo(1, "denied=give"), "Player without permission used /give.");
emit("onPlayerCommand", 0, "/give", "");
check(messageTo(0, "syntax=/give <target> <item> [amount=1]") && messageTo(0, "error=target:missing target"), "Missing argument did not use configured templates.");
emit("onPlayerCommand", 0, "/give", "1 itmw_schwert1 three");
check(messageTo(0, "error=amount:integer"), "Invalid number did not use the game mode's error detail.");
emit("onPlayerCommand", 0, "/give", "missing itmw_schwert1");
check(messageTo(0, "error=target:player missing"), "Player lookup did not use the game mode's error detail.");
emit("onPlayerCommand", 0, "/mode", "nope");
check(messageTo(0, "error=mode:choose ") && messageTo(0, "OneHandedSword"), "Invalid enum did not format the allowed values.");
emit("onPlayerCommand", 0, "/explode", "");
check(messageTo(0, "failed=explode") && !messageTo(0, "private handler error"), "Handler failure exposed the exception or ignored configuration.");
emit("onPlayerCommand", 0, "/say", "hello  \"quoted\" world");
check(messageTo(0, "echo:hello  \"quoted\" world"), "[Rest] text or string result failed.");
emit("onPlayerCommand", 0, "/commands", "");
check(messageTo(0, "command-list") && messageTo(0, "[amount=1] :: Gives an item to a player"), "Help did not use the configured header or entry.");
emit("onPlayerCommand", 0, "/commands", "give");
check(messageTo(0, "aliases=/g"), "Help did not format command aliases.");
emit("onPlayerCommand", 0, "/commands", "missing");
check(messageTo(0, "unknown=missing"), "Help did not use the configured unknown command template.");
messages.clear();
emit("onPlayerCommand", 1, "/commands", "");
check(messageTo(1, "/say") && !messageTo(1, "/give"), "Help for a player without permission listed /give.");
local count = messages.len();
emit("onPlayerCommand", 0, "/unknown", "");
check(messages.len() == count, "Unknown command produced output (other handlers must be able to own it).");
emit("breakCommandTemplate");
messages.clear();
emit("onPlayerCommand", 0, "/give", "");
check(messages.len() == 1 && messageTo(0, "syntax=/give"), "An invalid template prevented the independent usage reply.");
emit("onPlayerCommand", 0, "/wait", "0.5s");
for (local i = 0; i < 9; i++) tick(); check(!("waited" in marks), "Async command finished too early.");
tick(); tick(); check("waited" in marks, "Async command did not finish.");

// --- Typed protocol: server -> client ---
check(sentPackets.len() == 1, "Server did not send the message.");
local packet = sentPackets[0];
check(packet.values[0] == 250 && packet.values[1] == 7, "Header (channel, id) mismatch.");
local received = null;
CSharpProtocol.on(TestMessage, function(message) { received = message; });
check(CSharpProtocol.dispatch(packet), "Client did not accept the server packet.");
check(received.number == 123 && received.text == "Café" && received.ratio == 0.5 && received.flag == true, "Client scalars.");
check(received.where.x == 1.0 && received.where.z == 3.0 && received.tint.g == 20 && received.kind == 2, "Client structs/enums.");
check(received.values.len() == 3 && received.values[1] == -2 && received.names[1] == "b" && received.item == "ITMW_SCHWERT1", "Client arrays.");
check(received.small == 200 && received.mid == -300 && received.uMid == 60000 && received.tiny == -5, "Client integer widths.");

// --- Typed protocol: client -> server ---
CSharpProtocol.send(TestMessage(5, "reply", 0.25, false, { x = 4.0, y = 5.0, z = 6.0 }, { r = 1, g = 2, b = 3 }, 1,
    [7, 8], ["x"], "ITAR_PAL_H", 1, 2, 3, 7, -1));
check(clientPackets.len() == 1, "Client did not send.");
emit("onPacket", 1, clientPackets[0]);
check("fromClient" in marks, "Server did not decode the client message.");
local other = Packet(); other.writeUInt8(1); other.writeString("someone else's packet");
emit("onPacket", 1, other); // different channel: ignored without errors

function limited(player, value, size = 7) {
    local request = Packet();
    request.writeUInt8(250); request.writeUInt16(9); request.writeInt32(value);
    request.bytesUsed = size;
    emit("onPacket", player, request);
    return request.offset;
}
check(limited(0, 1, 1000) == 2 && !marked("limited-0-1"), "Oversized packet was decoded.");
check(limited(0, 2) == 3 && marked("limited-0-2"), "The first valid packet was blocked.");
check(limited(0, 3) == 2 && !marked("limited-0-3"), "Rate-limited packet was decoded.");
check(limited(1, 3) == 3 && marked("limited-1-3"), "The rate limit was shared across players.");
emit("onPlayerDisconnect", 1, 0);
emit("onPlayerJoin", 1);
check(limited(1, 4) == 3 && marked("limited-1-4"), "A new connection inherited the old rate limit.");
tick(1000);
check(limited(0, 5) == 3 && marked("limited-0-5"), "The per-player allowance did not reset.");

csharpStop();
foreach (name, entries in handlers) check(entries.len() == 0, "Leaked handler: " + name);
print("PASS: timers, async on the game thread, attribute commands with permissions/help, typed protocol both directions.\n");
