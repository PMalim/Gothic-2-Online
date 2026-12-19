handlers <- {}; marks <- {}; timers <- {}; actions <- [];
function check(value,message){if(!value)throw message;}
function mark(name){marks[name] <- true;}
function addEventHandler(name,callback,priority=9999){if(!(name in handlers))handlers[name] <- [];handlers[name].append({callback=callback,priority=priority});return true;}
function removeEventHandler(name,callback){if(!(name in handlers))return false;foreach(i,e in handlers[name])if(e.callback==callback){handlers[name].remove(i);return true;}return false;}
function emit(name,...){if(!(name in handlers))return;local args=[getroottable()];args.extend(vargv);foreach(e in clone handlers[name])e.callback.acall(args);}
function callEvent(name,...){local args=[getroottable(),name];args.extend(vargv);emit.acall(args);return true;}
function getTickCount(){return 0;}
function getMaxSlots(){return 16;}
function getTime(){return {day=2,hour=10,min=15};}
function getPlayerScale(id){return {x=1.0,y=2.0,z=3.0};}
function getNpcHostPlayer(id){return -1;}
function getPlayerHealth(id){return null;}
function getNpcAction(id,index){return {type=22,id=8,status=1};}
Daedalus <- {function instance(name){return {name="Hero",health=100};}};
getconsttable().RELIABLE_ORDERED <- 77;
class Vec3 {
 x=0.0;y=0.0;z=0.0;
 constructor(a=0.0,b=0.0,c=0.0){x=a;y=b;z=c;}
 function normalize(){return this;}
 static function cross(a,b){return Vec3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);}
}
class Mat4 {function setScaling(scale){check(scale.x==4.0,"Incorrect scale argument.");}}
class Packet {
 values=null;offset=0;bitsUsed=0;bytesUsed=0;
 constructor(){values=[];}
 function writeBool(v){values.append(v);} function readBool(){return values[offset++];}
 function writeInt8(v){values.append(v);} function readInt8(){return values[offset++];}
 function writeUInt8(v){values.append(v);} function readUInt8(){return values[offset++];}
 function writeInt16(v){values.append(v);} function readInt16(){return values[offset++];}
 function writeUInt16(v){values.append(v);} function readUInt16(){return values[offset++];}
 function writeInt32(v){values.append(v);} function readInt32(){return values[offset++];}
 function writeUInt32(v){values.append(v);} function readUInt32(){return values[offset++];}
 function writeFloat(v){values.append(v);} function readFloat(){return values[offset++];}
 function writeString(v){values.append(v);} function readString(){return values[offset++];}
 function writeBlob(v){values.append(v);} function readBlob(){return values[offset++];}
 function send(id,reliability){check(id==0&&reliability==77,"Packet enum mapping failed.");}
}
class NpcAction {}
function pushNpcAction(npc,action){local p=Packet();action.onSerialize(p);check(p.readInt32()==77,"Custom action serialization failed.");actions.append(action);return 1;}
function clearNpcActions(npc){actions.clear();}
function setTimer(func,interval,count,...){timers[10] <- {func=func,args=vargv,count=count};return 10;}
// G2O drops a timer by itself after its last execution; the SDK must not kill it again.
function fireTimer(id){local t=timers[id];local args=[getroottable()];args.extend(t.args);t.func.acall(args);if(t.count==1&&id in timers)delete timers[id];}
function killTimer(id){if(id in timers)delete timers[id];}
function cancelEvent(){mark("cancelled");}
check(csharpStart(assemblyPath,"BridgeTests.FullApiGamemode"),"Full API did not start.");
check("full-start" in marks,"Full API assertions did not finish.");
fireTimer(10);
actions[0].onFinished(16,true);
local packet=Packet();packet.writeInt32(123);emit("onPacket",0,packet);
local damage={damage=40};emit("onPlayerDamage",0,-1,damage);
check(damage.damage==17&&"cancelled" in marks,"Typed damage update failed.");
emit("verifyFullApi");
foreach(name in ["timer","custom9","finished","serialized","damage","verified"])check(name in marks,"Missing callback result: "+name);
csharpStop();
foreach(name,entries in handlers)check(entries.len()==0,"Handler leaked: "+name);
check(timers.len()==0&&actions.len()==0,"Owned resources leaked.");
print("PASS: concrete full API, packets, blobs, math, records, callbacks, custom actions, timers, event scope and cleanup.\n");
