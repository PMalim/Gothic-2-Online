// Mock G2O 0.3.9 for the complete typed SDK layer (Character/Player/Npc/Server/ServerEvents).
// Functions without an explicit mock are recorded by a root-table delegate: calls[] gets "name(arg,...)"
// and the value from results[name] is returned. The delegate is removed before the module unloads.
handlers <- {}; marks <- {}; calls <- []; results <- {}; groundItems <- {}; nextGroundItem <- 5;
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
function handlerCount(name) { return name in handlers ? handlers[name].len() : 0; }
function called(text) { foreach (c in calls) if (c == text) return true; return false; }
function clearCalls() { calls.clear(); }
function setResult(name, value) { results[name] <- value; }
snapshotWorlds <- {};
function setSnapshotWorld(id, world) { snapshotWorlds[id] <- world; }
function getPlayerWorld(id) {
    return id in snapshotWorlds ? snapshotWorlds[id] : ("getPlayerWorld" in results ? results.getPlayerWorld : null);
}
function cancelEvent() { calls.append("cancelEvent()"); }
function getTickCount() { return 0; }
function getMaxSlots() { return 16; }
function getTime() { return { day = 3, hour = 21, min = 45 }; }
function isPlayerConnected(id) { return id == 0 || id == 1 || id == 16; }
function isNpc(id) { return id == 16; }
function createNpc(name, instance) { emit("onNpcCreated", 16); return 16; }
function destroyNpc(id) { emit("onNpcDestroyed", id); return true; }

class Vec3 { x = 0.0; y = 0.0; z = 0.0; constructor(a = 0.0, b = 0.0, c = 0.0) { x = a; y = b; z = c; } }
class Vec2i { x = 0; y = 0; constructor(a = 0, b = 0) { x = a; y = b; } }
class Color { r = 0; g = 0; b = 0; a = 255; constructor(red = 0, green = 0, blue = 0) { r = red; g = green; b = blue; } }
class Way {
    start = null; end = null;
    constructor(world, a, b) { check(world == "NEWWORLD\\NEWWORLD.ZEN", "Way world."); start = a; end = b; }
    function getWaypoints() { return [start, "WP_MIDDLE", end]; }
    function getCountWaypoints() { return 3; }
}
class Packet {
    values = null; offset = 0;
    constructor() { values = []; }
    function writeInt32(v) { values.append(v); } function readInt32() { return values[offset++]; }
    function send(id, reliability) { calls.append("packet.send(" + id + "," + reliability + ")"); }
    function sendStreamed(id, reliability) { calls.append("packet.sendStreamed(" + id + "," + reliability + ")"); }
    function sendToAll(reliability) { calls.append("packet.sendToAll(" + reliability + ")"); }
}
class ItemGround {
    id = 0; instance = ""; amount = 1; physicsEnabled = false; world = ""; virtualWorld = 0; pos = null; rot = null;
    constructor(itemId, o) {
        id = itemId; instance = o.instance; amount = o.amount; physicsEnabled = o.physicsEnabled; world = o.world; virtualWorld = o.virtualWorld;
        pos = Vec3(o.position.x, o.position.y, o.position.z); rot = Vec3(o.rotation.x, o.rotation.y, o.rotation.z);
    }
    function getPosition() { return Vec3(pos.x, pos.y, pos.z); }
    function setPosition(x, y, z) { pos = Vec3(x, y, z); }
    function getRotation() { return Vec3(rot.x, rot.y, rot.z); }
    function setRotation(x, y, z) { rot = Vec3(x, y, z); }
}
ItemsGround <- {
    function create(o) { local id = nextGroundItem++; groundItems[id] <- ItemGround(id, o); return id; }
    function getById(id) { return id in groundItems ? groundItems[id] : null; }
    function destroy(id) { delete groundItems[id]; }
};

// Native constants intentionally differ from C# enum ordinals, so casts instead of mapping fail.
local constants = {
    HAND_LEFT = 50, HAND_RIGHT = 51, DAMAGE_CTX = 60, EQUIPMENT_CTX = 61, WEAPON_1H = 71, WEAPON_2H = 72, WEAPON_BOW = 73, WEAPON_CBOW = 74,
    WEAPONMODE_NONE = 80, WEAPONMODE_FIST = 81, WEAPONMODE_DAG = 82, WEAPONMODE_1HS = 83, WEAPONMODE_2HS = 84, WEAPONMODE_BOW = 85,
    WEAPONMODE_CBOW = 86, WEAPONMODE_MAG = 87, WEAPONMODE_MAX = 88, AC_SPEED_HACK = 90, RELIABLE = 76, RELIABLE_ORDERED = 77,
    DAMAGE_FIRE = 33, TALENT_SMITH = 112, ATTACK_FORWARD = 7
};
foreach (name, value in constants) getconsttable()[name] <- value;

getroottable().setdelegate({
    function _get(key) {
        if (typeof key != "string") throw null;
        return function(...) {
            local text = key + "(";
            foreach (i, a in vargv) { if (i > 0) text += ","; text += a == null ? "null" : a.tostring(); }
            calls.append(text + ")");
            return key in results ? results[key] : null;
        };
    }
});

check(csharpStart(assemblyPath, "BridgeTests.FullTypedGamemode"), "Full typed SDK start failed.");
check("started" in marks, "Typed API assertions did not complete.");

// Events: each native payload must reach the typed handler as concrete objects.
emit("onPlayerDead", 0, 16);
emit("onPlayerDead", 1, -1);
emit("onPlayerChangeHealth", 0, 100, 40);
emit("onPlayerChangeMana", 16, 10, 5);
emit("onPlayerChangeWeaponMode", 0, 80, 83);
emit("onPlayerEquipArmor", 0, "ITAR_PAL_H");
emit("onPlayerEquipRing", 0, 51, null);
emit("onPlayerEquipSpell", 0, 3, "ITRU_FIREBOLT");
emit("onPlayerChangeFocus", 0, -1, 16);
emit("onPlayerChangeColor", 0, 255, 128, 0);
emit("onPlayerChangeChunk", 0, Vec2i(3, -4));
emit("onPlayerEnterWorld", 0, "NEWWORLD\\NEWWORLD.ZEN");
emit("onPlayerChangeWorld", 0, "ADDON\\ADDONWORLD.ZEN", "START");
local dropped = ItemGround(9, { instance = "ITFO_APPLE", amount = 3, physicsEnabled = true, world = "NEWWORLD\\NEWWORLD.ZEN", virtualWorld = 2,
    position = { x = 1.0, y = 2.0, z = 3.0 }, rotation = { x = 0.0, y = 90.0, z = 0.0 } });
emit("onPlayerTakeItem", 0, dropped);
emit("onPlayerSpellCast", 0, "ITRU_FIREBOLT", 2);
emit("onPlayerUseCheat", 1, 90);
emit("onPlayerSpawnForPlayer", 0, 16);
local packet = Packet(); packet.writeInt32(321); emit("onPacket", 1, packet);
emit("onTime", 3, 21, 45);
emit("onNpcChangeHostPlayer", 16, 1, -1);
emit("onNpcActionFinished", 16, 22, 8, true);
emit("onBan", { name = "Griefer", reason = "test" });
emit("verifyEvents");
check("events" in marks, "Typed event assertions did not complete.");
check(called("cancelEvent()"), "Cancellable typed events did not cancel.");

csharpStop();
getroottable().setdelegate(null);
foreach (name, entries in handlers) check(entries.len() == 0, "Typed SDK leaked an event subscription: " + name);
print("PASS: full typed layer - stats, appearance, equipment, admin, NPC actions, world, bans, waypoints, ground items, typed events and cancellation.\n");
