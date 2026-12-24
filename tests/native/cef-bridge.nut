handlers <- {}; serverPackets <- []; clientPackets <- []; page <- []; clock <- 0; cancelledRequests <- {};
function check(value, message) { if (!value) throw message; }
function getTickCount() { return clock; }
function getMaxSlots() { return 16; }
function cancelled(name) { cancelledRequests[name] <- true; }
function isPlayerConnected(id) { return id == 0 || id == 1; }
function addEventHandler(name, callback, priority = 9999) {
    if (!(name in handlers)) handlers[name] <- [];
    handlers[name].append({ callback = callback, priority = priority }); return true;
}
function removeEventHandler(name, callback) {
    foreach (i, entry in handlers[name]) if (entry.callback == callback) { handlers[name].remove(i); return true; }
    return false;
}
function emit(name, ...) {
    local snapshot = clone handlers[name];
    snapshot.sort(@(a, b) a.priority <=> b.priority);
    local args = [getroottable()]; args.extend(vargv);
    foreach (entry in snapshot) entry.callback.acall(args);
}
const RELIABLE_ORDERED = 2;
const DISCONNECTED = 0;
const LOST_CONNECTION = 1;
const HAS_CRASHED = 2;
class Packet {
    values = null; offset = 0; bytesUsed = 0;
    constructor() { values = []; }
    function writeUInt8(v) { values.append(v); bytesUsed++; }
    function writeUInt16(v) { values.append(v); bytesUsed += 2; }
    function writeString(v) { values.append(v); bytesUsed += v.len() + 2; }
    function readUInt8() { return values[offset++]; }
    function readUInt16() { return values[offset++]; }
    function readString() { return values[offset++]; }
    function readInt32() { return values[offset++]; }
    function send(a, b = null) {
        if (b == null) clientPackets.append(this);
        else serverPackets.append({ to = a, packet = this });
    }
    function sendToAll(reliability) { serverPackets.append({ to = -1, packet = this }); }
}
function deliverClient(index, player) { emit("onPacket", player, clientPackets[index]); }

check(csharpStart(assemblyPath, "BridgeTests.CefGamemode", 1250), "CEF game mode failed to start.");
includeScript(sourceRoot + "/src/Client/cef/bridge.nut");
check(serverPackets.len() == 2 && serverPackets[0].to == 0 && serverPackets[1].to == -1, "CEF targets.");
CSharpProtocol.dispatch(serverPackets[0].packet);
CSharpProtocol.dispatch(serverPackets[1].packet);
check(CSharpCef.pending.len() == 2 && page.len() == 0, "CEF should queue until ready.");

CSharpCef.attach({ function call(method, name = null, json = null) { page.append([method, name, json]); } });
g2oCefReady();
check(page.len() == 2 && page[0][0] == "g2oCefReceive" && page[0][1] == "test.early"
    && page[0][2].find("\\u00E9") != null && page[1][1] == "test.broadcast", "Queue order/ASCII JSON.");
deliverClient(0, 0);
CSharpProtocol.dispatch(serverPackets[2].packet);
check(page[2][1] == "test.ready" && page[2][2] == "{\"player\":0}", "CEF ready round trip.");

g2oCefSend("@ready", "{}");
check(clientPackets.len() == 1, "The page used a reserved event through the application API.");
g2oCefSend("test.echo", "{\"text\":\"caf\\u00e9\"}");
deliverClient(1, 1);
check(serverPackets[3].to == 1, "CEF echo changed the sender.");
CSharpProtocol.dispatch(serverPackets[3].packet);
check(page[3][1] == "test.reply" && page[3][2].find("caf\\u00E9") != null, "Typed JSON did not round-trip.");

g2oCefSend("test.echo", "{");
deliverClient(2, 1);
g2oCefSend("test.removed", "{}");
deliverClient(3, 1);
g2oCefSend("test.echo", "{\"text\":\"large packet\"}");
clientPackets[4].bytesUsed = 20000;
deliverClient(4, 1);
check(serverPackets.len() == 4 && clientPackets[4].offset == 2, "Invalid events must be ignored and large packets skipped before decoding.");

for (local i = 0; i < 40; ++i) {
    g2oCefSend("test.echo", "{\"text\":\"ping\"}");
    deliverClient(clientPackets.len() - 1, 0);
}
check(serverPackets.len() == 35, "Per-player CEF event limit.");
clock += 1000;
emit("onTick");
g2oCefSend("test.echo", "{\"text\":\"next second\"}");
deliverClient(clientPackets.len() - 1, 0);
check(serverPackets.len() == 36, "CEF rate limit did not reset.");

function request(id, text, delay, player = 0) {
    g2oCefRequest("{\"id\":\"" + id + "\",\"name\":\"test.request\",\"payload\":{\"text\":\"" + text + "\",\"delay\":" + delay + "}}");
    deliverClient(clientPackets.len() - 1, player);
}
local sent = serverPackets.len();
request("id-1", "done", 50);
clock += 50; emit("onTick");
check(serverPackets.len() == sent + 1 && serverPackets.top().to == 0, "Request did not reply to its caller.");
CSharpProtocol.dispatch(serverPackets.top().packet);
check(page.top()[1] == "@response" && page.top()[2].find("id-1") != null && page.top()[2].find("done") != null, "Request reply missing id or payload.");

request("id-2", "client-abort", 1000);
g2oCefCancel("\"id-2\"");
deliverClient(clientPackets.len() - 1, 1);
check(!("client-abort" in cancelledRequests), "Another player cancelled a request.");
g2oCefCancel("\"id-2\"");
deliverClient(clientPackets.len() - 1, 0);
check("client-abort" in cancelledRequests, "Browser abort did not signal the handler.");

request("id-3", "page-closed", 1000);
CSharpCef.closePage();
deliverClient(clientPackets.len() - 1, 0);
check("page-closed" in cancelledRequests && page.top()[0] == "g2oCefClosed", "Page close did not cancel its requests.");

request("id-4", "disconnected", 1000, 1);
emit("onPlayerDisconnect", 1, 0);
check("disconnected" in cancelledRequests, "Player disconnect did not cancel the request.");

request("id-5", "server-timeout", 60000);
clock += 30000; emit("onTick");
check("server-timeout" in cancelledRequests, "Server timeout did not cancel the request.");
CSharpProtocol.dispatch(serverPackets.top().packet);
check(serverPackets.len() == sent + 2 && page.top()[2].find("timeout") != null, "Expected only the timeout reply.");
request("id-6", "gamemode-stop", 1000);
csharpStop();
check("gamemode-stop" in cancelledRequests, "Game-mode shutdown did not cancel the request.");
foreach (name, entries in handlers) check(entries.len() == 0, "Leaked handler after stopping CEF: " + name);
print("PASS: typed CEF messages, ready queue, targeting, Unicode, packet bounds and rate limit.\n");
