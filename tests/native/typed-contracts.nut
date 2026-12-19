handlers <- {};
marks <- {};
actors <- {};
clock <- 0;
cancelled <- false;
attackCount <- 0;
function check(condition, message) { if (!condition) throw message; }
function addEventHandler(name, callback, priority = 9999) {
    if (!(name in handlers)) handlers[name] <- [];
    handlers[name].append({ callback = callback, priority = priority }); return true;
}
function removeEventHandler(name, callback) {
    if (!(name in handlers)) return false;
    foreach (i, entry in handlers[name]) if (entry.callback == callback) { handlers[name].remove(i); return true; }
    return false;
}
reverseOrder <- false; // true: handlers run in reverse priority order (seen on a real G2O server)
function emit(name, ...) {
    if (!(name in handlers)) return;
    local snapshot = clone handlers[name];
    snapshot.sort(function(a, b) { return reverseOrder ? b.priority <=> a.priority : a.priority <=> b.priority; });
    local args = [getroottable()]; args.extend(vargv);
    foreach (entry in snapshot) entry.callback.acall(args);
}
function mark(name) { marks[name] <- true; }
function getTickCount() { return clock; }
function getMaxSlots() { return 16; }
function isPlayerConnected(id) { return id in actors && actors[id].connected; }
function isNpc(id) { return id >= 16 && id in actors; }
function actor() { return { connected = true, health = 100, position = { x = 0.0, y = 0.0, z = 0.0 } }; }
actors[0] <- actor();
function getPlayerHealth(id) { return actors[id].health; }
function setPlayerHealth(id, value) { actors[id].health = value; }
function getPlayerPosition(id) { return actors[id].position; }
function setPlayerPosition(id, x, y, z) { actors[id].position = { x = x, y = y, z = z }; }
function createNpc(name, instance) {
    local id = 16; while (id in actors) id++;
    actors[id] <- actor(); emit("onNpcCreated", id); return id;
}
function destroyNpc(id) { delete actors[id]; emit("onNpcDestroyed", id); }
function npcAttackMelee(id, enemy, attackType, combo, turn) { check(attackType == 7, "Enum was cast instead of mapped to G2O."); attackCount++; }
function cancelEvent() { cancelled = true; }
function fireNested() { emit("nested"); }
getconsttable().ATTACK_FORWARD <- 7; // Intentionally differs from the C# enum value.
getconsttable().DISCONNECTED <- 41;
getconsttable().LOST_CONNECTION <- 42;
getconsttable().HAS_CRASHED <- 43;

check(csharpStart(assemblyPath, "BridgeTests.TypedContractGamemode"), "Typed SDK start failed.");
check("started" in marks, "Initial typed assertions did not complete.");
check(attackCount == 1, "Invalid attack inputs reached the native API.");

// Invalid native payloads must not reach the strongly typed handler.
emit("onPlayerCommand", 0, "/bad");
emit("onPlayerCommand", "0", "/bad", "params");
emit("onPlayerCommand", 0, "/test", "params");
local damage = { flags = 4, damage = 40, item_instance = "ITMW_SCHWERT1", distance = 100, spell_id = -1, spell_level = 0, node = "" };
emit("onPlayerDamage", 0, 16, damage);
check("damage" in marks && damage.damage == 15 && cancelled, "Typed damage mutation or cancellation failed.");
emit("afterDamage"); check("afterDamage" in marks, "Event lifetime checks failed.");

actors[0].connected = false;
emit("onPlayerDisconnect", 0, 41);
emit("afterDisconnect"); check("disconnected" in marks, "Player invalidation failed.");
actors[0].connected = true;
emit("onPlayerJoin", 0); check("reconnected" in marks, "Player id reuse was not isolated.");
actors[0].connected = false; emit("onPlayerDisconnect", 0, 0); actors[0].connected = true;
reverseOrder = true; emit("onPlayerJoin", 0); reverseOrder = false;
emit("checkJoinOrder"); check("joinOrder" in marks, "Player from onPlayerJoin was invalidated when handlers ran in reverse order.");
clock = -16; emit("onTick");
clock = 16; emit("onTick");
emit("verifyClock"); check("clock" in marks, "32-bit clock wrap handling failed.");
csharpStop();
check(actors.len() == 1, "Typed SDK cleanup leaked an NPC.");
foreach (name, entries in handlers) check(entries.len() == 0, "Typed SDK leaked an event subscription.");
print("PASS: typed values, event contracts, connection generations, NPC id reuse, enum mapping, scoped damage, 32-bit clock.\n");
