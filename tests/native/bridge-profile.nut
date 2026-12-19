// Bridge stage profile: times allocation, native round trip and decoding separately (BridgeProfile.cs).
handlers <- {};
function addEventHandler(name, callback, priority = 9999) {
    if (!(name in handlers)) handlers[name] <- [];
    handlers[name].append(callback); return true;
}
function removeEventHandler(name, callback) {
    foreach (i, c in handlers[name]) if (c == callback) { handlers[name].remove(i); return true; }
    return false;
}
function nativeHandlers(name) { return name in handlers ? handlers[name].len() : 0; }
class Vec3 { x = 0.0; y = 0.0; z = 0.0; constructor(a = 0.0, b = 0.0, c = 0.0) { x = a; y = b; z = c; } }
class Vec2i { x = 0; y = 0; constructor(a = 0, b = 0) { x = a; y = b; } }
class Color { r = 0; g = 0; b = 0; a = 255; constructor(red = 0, green = 0, blue = 0) { r = red; g = green; b = blue; } }
function getTickCount() { return 0; }
function getMaxSlots() { return 16; }
function isPlayerConnected(id) { return id >= 0 && id < 16; }
function isPlayerSpawned(id) { return true; }
function isPlayerDead(id) { return false; }
function getPlayerHealth(id) { return 100; }
function getPlayerMaxHealth(id) { return 200; }
function getPlayerWorld(id) { return "NEWWORLD\\NEWWORLD.ZEN"; }
function getPlayerVirtualWorld(id) { return 0; }
function getPlayerPosition(id) { return Vec3(100.5, 200.25, -300.0); }
function getPlayerChunk(id) { return Vec2i(3, -4); }
function getPlayerColor(id) { return Color(255, 128, 0); }
function getTime() { return { day = 3, hour = 21, min = 45 }; }
// Same work done entirely inside Squirrel, to separate VM cost from bridge cost.
function squirrelPositionLoop(count) {
    local sum = 0.0;
    for (local i = 0; i < count; i++) { local p = getPlayerPosition(0); sum += p.x + p.y + p.z; }
    return sum;
}
function emitLoop(name, count) {
    local chunk = Vec2i(5, 6);
    for (local i = 0; i < count; i++) {
        local list = handlers[name];
        foreach (h in list) {
            if (name == "onPlayerChangeChunk") h.call(getroottable(), 0, chunk);
            else h.call(getroottable(), 0, 100, 90);
        }
    }
}
if (!csharpStart(assemblyPath, "BridgeTests.BridgeProfile")) throw "Benchmark start failed.";
csharpStop();
