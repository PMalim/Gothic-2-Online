// 500 NPCs (first id 32) and 32 players for NpcLoadBenchmark.cs.
handlers <- {}; nextNpc <- 32;
function addEventHandler(name, callback, priority = 9999) { if (!(name in handlers)) handlers[name] <- []; handlers[name].append(callback); return true; }
function removeEventHandler(name, callback) { foreach (i, c in handlers[name]) if (c == callback) { handlers[name].remove(i); return true; } return false; }
function emit(name, ...) { if (!(name in handlers)) return; local args = [getroottable()]; args.extend(vargv); foreach (c in clone handlers[name]) c.acall(args); }
class Vec3 { x = 0.0; y = 0.0; z = 0.0; constructor(a = 0.0, b = 0.0, c = 0.0) { x = a; y = b; z = c; } }
function getTickCount() { return 0; }
function getMaxSlots() { return 32; }
function isPlayerConnected(id) { return id < 32 || id < nextNpc; }
function isNpc(id) { return id >= 32 && id < nextNpc; }
function createNpc(name, instance) { local id = nextNpc++; emit("onNpcCreated", id); return id; }
function destroyNpc(id) { emit("onNpcDestroyed", id); return true; }
function isPlayerDead(id) { return false; }
function isPlayerSpawned(id) { return true; }
function getNpcHostPlayer(id) { return id % 32; }
function getNpcActionsCount(id) { return 0; }
function getPlayerWeaponMode(id) { return 3; }
function getPlayerHealth(id) { return 100; }
function getPlayerMaxHealth(id) { return 100; }
function getPlayerWorld(id) { return "NEWWORLD\\NEWWORLD.ZEN"; }
function getPlayerVirtualWorld(id) { return 0; }
function getPlayerPosition(id) { return Vec3(1.0, 2.0, 3.0); }
function setPlayerPosition(id, x, y, z) {}
function setPlayerAngle(id, angle, interpolate) {}
function playAni(id, name) {}
foreach (name, value in { WEAPONMODE_NONE = 0, WEAPONMODE_FIST = 1, WEAPONMODE_DAG = 2, WEAPONMODE_1HS = 3, WEAPONMODE_2HS = 4,
    WEAPONMODE_BOW = 5, WEAPONMODE_CBOW = 6, WEAPONMODE_MAG = 7, WEAPONMODE_MAX = 8 }) getconsttable()[name] <- value;
function squirrelNpcLoop(count) {
    local sum = 0.0;
    for (local n = 0; n < count; n++)
        for (local id = 32; id < 132; id++) {
            if (isPlayerDead(id) || getNpcHostPlayer(id) == -1) continue;
            local p = getPlayerPosition(id); sum += p.x + getNpcActionsCount(id) + getPlayerWeaponMode(id);
        }
    return sum;
}
if (!csharpStart(assemblyPath, "BridgeTests.NpcLoadBenchmark")) throw "NPC load start failed.";
csharpStop();
