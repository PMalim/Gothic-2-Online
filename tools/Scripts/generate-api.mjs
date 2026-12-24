import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const source=JSON.parse(fs.readFileSync(path.join(root,'src/Bindings/g2o-0.4.2.0.json'),'utf8'));
const out=path.join(root,'src/GothicOnline.Server/Api/Generated');
const bindings=[], coverage=[], bindingIds=[], eventShapes=[];
const pas=s=>s.replace(/(^|_)([a-z])/g,(_,a,b)=>b.toUpperCase());
const cname=s=>({queue:'ScriptQueue',JSON:'JsonApi'})[s]??s;
const esc=s=>JSON.stringify(s);
const ident=s=>['params','public','event','from','base','new','end'].includes(s)?'@'+s:s;
const xml=s=>s.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replace(/\r?\n/g,' ');
const comment=x=>'    /// <summary>'+xml(x.description||x.name||'G2O API')+'</summary>\n';
const errata=[
 ['DamageDescription.vfx_hit','Excluded: explicitly client-only in the source documentation.'],
 ['ItemGround','Instance wrapper, despite static=true in documentation.'],
 ['Packet.bitsUsed/bytesUsed','Read-only; assigning throws on server 0.3.9.3.'],
 ['Vec2i.width/height','int aliases, verified integer on server 0.3.9.3.'],
 ['Mat4.setScaling','void SetScaling(Vec3 scale); verified on server 0.3.9.3.'],
 ['queue.push','Push(ScriptValue value); verified on server 0.3.9.3.'],
 ['Packet/queue','Added default constructors; verified on server 0.3.9.3.'],
 ['ItemsGround.getById','Nullable as described in the documentation.'],
 ['ban','Optional middle parameter represented by a separate overload.'],
 ['setPlayerWorld','Original three arguments retained; nullable startPointName overload permits the native default.'],
 ['JSON.dump_utf8 / JSON.dump_ansi','The SDK enforces ensureAscii because G2O 0.4.1.3 preserves non-ASCII output with that option.'],
 ['JSON.parse_ansi','The SDK passes UTF-8 text because G2O 0.4.1.3 decodes Unicode escapes to UTF-8 even in this entry point.'],
 ['JSON text','The bridge converts UTF-8 values to and from the configured game code page at the boundary.'],
 ['PerformanceCounter.count / PerformanceCounter.duration','Use long to retain the Squirrel integer range on x64.'],
 ['PrecisionUnit.MILISECONDS','The managed name is Milliseconds. The native spelling is retained for lookup.']
];
const precisionNames = {
 Nanoseconds:'PrecisionUnit.NANOSECONDS', Microseconds:'PrecisionUnit.MICROSECONDS', Milliseconds:'PrecisionUnit.MILISECONDS'
};
const enummaps={
 Hand:{Left:'HAND_LEFT',Right:'HAND_RIGHT'},
 PacketReliability:Object.fromEntries(['UNRELIABLE','UNRELIABLE_SEQUENCED','RELIABLE','RELIABLE_ORDERED','RELIABLE_SEQUENCED'].map(s=>[pas(s.toLowerCase()),s])),
 Weather:{Snow:'WEATHER_SNOW',Rain:'WEATHER_RAIN'},
 PlayerContext:{Damage:'DAMAGE_CTX',Equipment:'EQUIPMENT_CTX'},
 DamageType:Object.fromEntries(source.constants.find(c=>c.category==='Damage').elements.map(x=>[pas(x.name.replace('DAMAGE_','').toLowerCase()),x.name])),
 Talent:Object.fromEntries(source.constants.find(c=>c.category==='Talent').elements.map(x=>['Value'+pas(x.name.replace('TALENT_','').toLowerCase()),x.name])),
 WeaponMode:{None:'WEAPONMODE_NONE',Fists:'WEAPONMODE_FIST',Dagger:'WEAPONMODE_DAG',OneHandedSword:'WEAPONMODE_1HS',TwoHandedSword:'WEAPONMODE_2HS',Bow:'WEAPONMODE_BOW',Crossbow:'WEAPONMODE_CBOW',Magic:'WEAPONMODE_MAG',Maximum:'WEAPONMODE_MAX'},
 WeaponSkill:{OneHanded:'WEAPON_1H',TwoHanded:'WEAPON_2H',Bow:'WEAPON_BOW',Crossbow:'WEAPON_CBOW'},
 MeleeAttack:{Forward:'ATTACK_FORWARD',Left:'ATTACK_LEFT',Right:'ATTACK_RIGHT',Run:'ATTACK_RUN'},
 DisconnectReason:{Disconnected:'DISCONNECTED',LostConnection:'LOST_CONNECTION',Crashed:'HAS_CRASHED'},
 PrecisionUnit:precisionNames
};
function type(raw,ctx={},p={}) {
 let nullable=raw?.includes('|null')||p.default==='null';
 let t=(raw||'void').replace('|null','').replace('&','').trim();
 let n=(p.name||'').toLowerCase(), f=ctx.name||'', c=ctx.owner||'';
 if(t==='...')return 'ScriptValue[]';
 if(c==='Packet') {
  if((p.name||f.startsWith('read'))&&/(?:read|write)(?:U?Int)(8|16|32)/i.test(f)) t=({Int8:'sbyte',UInt8:'byte',Int16:'short',UInt16:'ushort',Int32:'int',UInt32:'uint'})[f.replace(/^(read|write)/,'')];
  if(f==='send'&&n==='playerid')return 'PlayerId';
  if(n==='reliability')t='PacketReliability';
 }
 if(['weather'].includes(n)&&c==='Sky')t='Weather';
 if(t==='int') {
  if(['npc_id','attacker_id'].includes(n))t='NpcId';
  else if(['host_id','current_id','previous_id'].includes(n)&&/HostPlayer/.test(f))t='PlayerId?';
  else if(c==='ItemGround'&&n==='id')t='GroundItemId';
  else if(['playerid','id','senderid','receiverid','spawnid','attackerid','victimid','enemy_id','killerid','oldfocusid','newfocusid'].includes(n)) {
   if(/timer/i.test(f))t='TimerId';
   else if(/^(kick|ban|getPlayerIP|getPlayerMacAddr|getPlayerSerial|getPlayerUID|getPlayerPing|isPlayerConnected)$/.test(f)||['onPlayerJoin','onPlayerDisconnect','onPlayerCommand','onPlayerMessage','onPacket'].includes(f))t='PlayerId';
   else t=['killerid','oldfocusid','newfocusid'].includes(n)?'EntityId?':'EntityId';
  }
  else if(['virtualworld','virtual_world'].includes(n))t='VirtualWorldId';
  else if(['itemgroundid'].includes(n)||(c==='ItemGround'&&n==='id'))t='GroundItemId';
  else if(['action_id'].includes(n))t='NpcActionId';
  else if(['action_type'].includes(n))t='NpcActionType';
  else if(['timerid'].includes(n))t='TimerId';
  else if(/weaponmode/i.test(n))t='WeaponMode';
  else if(n==='skillid')t='WeaponSkill';
  else if(['hand','handid'].includes(n))t='Hand';
  else if(n==='talentid')t='Talent';
  else if(n==='damagetype')t='DamageType';
  else if(n==='type'&&/PlayerContext/.test(f))t='PlayerContext';
  else if(n==='attack_type')t='MeleeAttack';
  else if(n==='reason'&&f==='onPlayerDisconnect')t='DisconnectReason';
 }
 if(t==='string') {
  if(n==='world')t='WorldName';
  else if(['waypoint','startwp','endwp','startpointname'].includes(n)||(f==='getWaypoint'&&n==='name')||(c==='Way'&&['start','end'].includes(n)))t='WaypointName';
  else if(['aniname'].includes(n))t='AnimationName';
  else if(n==='mdsname'||n==='overlay')t='MdsName';
  else if(['instance','item_instance','armorinstance','munition'].includes(n))t=/[Pp]layerInstance|createNpc/.test(f)?'NpcInstance':'ItemInstance';
 }
 const returns=!p.name;
 if(returns) {
  const overrides={createNpc:'NpcId',getNpcHostPlayer:'PlayerId?',pushNpcAction:'NpcActionId',getNpcActionType:'NpcActionType',getNpcLastActionId:'NpcActionId',getPlayerFocus:'EntityId?',getPlayerInstance:'NpcInstance?',getPlayerWorld:'WorldName?',getServerWorld:'WorldName',getPlayerVirtualWorld:'VirtualWorldId?',getPlayerWeaponMode:'WeaponMode',getPlayerAni:'AnimationName?',getPlayerOverlays:'MdsName[]?',getOnlinePlayers:'PlayerId[]',getStreamedPlayersByPlayer:'EntityId[]',getSpawnedPlayersForPlayer:'EntityId[]',findNearbyPlayers2d:'EntityId[]',findNearbyPlayers3d:'EntityId[]',setTimer:'TimerId?'};
  if(overrides[f])return overrides[f];
  if(/^getPlayer(Armor|MeleeWeapon|RangedWeapon|Helmet|Shield|Amulet|Ring|Belt|Spell)$/.test(f))return 'ItemInstance?';
  if(c==='ItemsGround'&&f==='create')return 'GroundItemId';
  if(c==='ItemsGround'&&f==='getById')return 'ItemGround?';
  if(c==='Way'&&f==='getWaypoints')return 'WaypointName[]';
 }
 const map={'array[int]':'int[]','[...eventName]':'string[]','[string, ...]':'string[]','[wpName...]':'WaypointName[]','{day, hour, min}':'WorldTime','{hour, min}':'ClockTime','{name, index}':'DaedalusSymbol','{bodyModel, bodyTxt, headModel, headTxt, teethTxt, skinColor}':'PlayerVisual','{x, y, z}':'Scale3','{name, x, y, z}':'WaypointInfo','[{aniName, layer}]':'FaceAnimation[]','{type, id, status}':'NpcActionInfo','array[{type, id}]':'NpcActionEntry[]','[{...}]':'BanInfo[]','array':'ScriptValue[]','array|table':'ScriptValue','any':'ScriptValue','function':'ScriptFunction','class':'NpcActionDefinition','instance':f==='pushNpcAction'?'NpcAction':f==='onSerialize'?'Packet':'ScriptInstance','table':['onBan','onUnban'].includes(f)?'BanInfo':'ScriptTable','blob':'Blob','distance':'float','queue':'ScriptQueue'};
 if(t.startsWith('{instance,'))t='GroundItemOptions';
 if(t.startsWith('{ serial')||t.startsWith('{serial'))t='BanInfo';
 t=map[t]||t;
 if(!/^[\w]+(\[\])?\??$/.test(t))throw new Error('Unmapped '+raw+' in '+f+' '+n);
 return t+(nullable&&!t.endsWith('?')?'?':'');
}
const kind={Null:1,Bool:2,Integer:4,Float:8,String:16,Array:32,Table:64,Object:128,Blob:256,Function:512};
function mask(t){let nullbit=t.endsWith('?')?1:0;t=t.replace(/\?$/,'');let v;
 if(t==='void')v=1;else if(t==='bool')v=2;else if(t.endsWith('[]'))v=32;else if(['float','double'].includes(t))v=8;else if(['string','WorldName','WaypointName','AnimationName','MdsName','ItemInstance','NpcInstance'].includes(t))v=16;
 else if(['BanInfo','GroundItemOptions','Scale3','PlayerVisual','WorldTime','ClockTime','DaedalusSymbol','WaypointInfo','NpcActionInfo'].includes(t))v=128|64;
 else if(t==='ScriptValue')v=1023;else if(t==='ScriptFunction')v=128|512;else if(t==='Blob')v=128|256;
 else if(source.classes.some(c=>cname(c.definition.name)===t)||['NativeObject','ScriptInstance','NpcActionDefinition','ScriptTable','ScriptClass'].includes(t))v=128;
 else v=4;
 return v|nullbit;}
// Records are read field by field inside the native module (one round trip, no Squirrel handle).
// Field order here is the positional order of the Kind::Array returned to C# (ApiRuntime.Decode).
const records={WorldTime:['day','hour','min'],ClockTime:['hour','min'],DaedalusSymbol:['name','index'],Scale3:['x','y','z'],
 WaypointInfo:['name','x','y','z'],PlayerVisual:['bodyModel','bodyTxt','headModel','headTxt','teethTxt','skinColor'],
 NpcActionInfo:['type','id','status'],FaceAnimation:['aniName','layer'],NpcActionEntry:['type','id'],
 Vec3Value:['x','y','z'],Vec2iValue:['x','y'],ColorValue:['r','g','b','a']};
// Functions returning these native classes also get a ...Value twin that returns the projected record.
const valueTwins={Vec3:'Vec3Value',Vec2i:'Vec2iValue',Color:'ColorValue'};
const projections=[];
function projectionOf(t){const base=t.replace(/\?$/,''),array=base.endsWith('[]'),element=array?base.slice(0,-2):base;
 if(!records[element])return -1;const key=(array?'[]':'')+element;let index=projections.findIndex(p=>p.key===key);
 if(index<0){index=projections.length;projections.push({key,array,fields:records[element]});}return index;}
const serviceClasses=['Daedalus','ItemsGround','Sky','Mds','NpcAction','JSON'];
function resultClass(t){const base=t.replace(/\?$/,'');const c=source.classes.find(c=>cname(c.definition.name)===base&&!serviceClasses.includes(c.definition.name));return c?c.definition.name:'';}
function bind(op,owner,name,ps,ret,variadic=false){let id=bindings.length;const projection=op==='Call'||op==='Get'?projectionOf(ret):-1;
 const result=projection>=0?32|(ret.endsWith('?')||ret.replace(/\?$/,'').endsWith('[]')?1:0):mask(ret);
 const textMode=owner==='JSON'?({parse_utf8:'ParseUtf8',parse_ansi:'ParseUtf8',dump_utf8:'DumpUtf8'})[name]:undefined;
 bindings.push({op,owner,name,min:ps.length,max:variadic?100000:ps.length,args:ps.map(mask),result,variadic,projection,cls:projection>=0?'':resultClass(ret),textMode});return id;}
function metadata(symbol,target,signature,status='mapped'){coverage.push({symbol,target,signature,status});}
function parameters(x,ctx){return (x.params||[]).map(p=>({name:p.name,type:type(p.type,ctx,p),default:p.default,variadic:p.type==='...'}));}
function defaults(p){let d=p.default;if(d===null||d===undefined)return '';
 if(d==='0'&&p.type.endsWith('Id'))return ' = default';
 if(d==='null')return ' = null';if(d==='true'||d==='false'||/^-?\d+(\.\d+)?$/.test(d))return ' = '+d+(p.type==='float'?'f':'');
 if(d.startsWith('"')) {if(p.type==='string')return ' = '+d; return '';}
 return '';}
function emitMethod(x,owner,service=false,rootMethod=false){let ctx={owner,name:x.name},ps=parameters(x,ctx),ret=type(x.returns?.type,ctx);
 if(owner==='Mat4'&&x.name==='setScaling'){ps=[{name:'scale',type:'Vec3',default:null}];ret='void';}
 if(owner==='queue'&&x.name==='push')ps=[{name:'value',type:'ScriptValue',default:null}];
 if(owner==='Packet'&&x.name==='writeBlob')ps=[{name:'value',type:'Blob',default:null}];
 if(owner==='PerformanceCounter'&&(x.name==='count'||x.name==='duration'))ret='long';
 let stat=x.static&&!service&&!rootMethod;
 const implicitServer=stat?ps.find(p=>source.classes.some(c=>cname(c.definition.name)===p.type)):null;
 const nativeOwner=service||stat?owner:'';
 const variadic=ps.some(p=>p.variadic),fixed=ps.filter(p=>!p.variadic);
 const id=bind('Call',nativeOwner,x.name,fixed.map(p=>p.type),ret,variadic);
 let args=ps.map(p=>ident(p.name));
 let sigps=ps.map((p,i)=>`${p.variadic?'params ':''}${p.type} ${ident(p.name)}${!p.variadic&&ps.slice(i+1).every(q=>q.default!=null||q.variadic)?defaults(p):''}`);
 if(stat&&!implicitServer)sigps.unshift('Server server');
 let module=stat?(implicitServer?`${ident(implicitServer.name)}.Module`:'server.Api.Runtime'):'Module';
 let target=stat||service||rootMethod?'null':'this';
 let array=variadic?`ApiRuntime.Concat([${args.slice(0,-1).join(', ')}], ${args.at(-1)})`:`[${args.join(', ')}]`;
 if(x.name==='setNpcHostPlayer')array='[npc_id, host_id?.Value ?? -1]';
 let call=`${module}.${ret==='void'?'InvokeVoid':`Invoke<${ret}>`}(${id}, ${target}, ${array})`;
 if(owner==='JSON'&&x.name.startsWith('dump_'))call=`Dump(${id}, ${args.join(', ')})`;
 if(x.returns?.type.endsWith('&'))call=`${module}.InvokeSelf(${id}, this, ${array})`;
 if(rootMethod&&x.name==='pushNpcAction')call=`Module.PushAction(${id}, npc_id, action)`;
 if(rootMethod&&x.name==='setTimer')call=`Module.SetTimer(${id}, func, interval, excecuteTimes, args)`;
 if(rootMethod&&x.name==='killTimer')call=`Module.KillTimer(${id}, timerId)`;
 if(rootMethod&&x.name==='setTimerExecuteTimes')call=`Module.SetTimerExecuteTimes(${id}, timerId, excecuteTimes)`;
 if(rootMethod&&x.name==='setTimerInterval')call=`Module.SetTimerInterval(${id}, timerId, interval)`;
 if(rootMethod&&x.name==='addEventHandler')call=`Module.AddEventHandler(${id}, eventName, func, priority)`;
 if(rootMethod&&x.name==='removeEventHandler')call=`Module.RemoveEventHandler(${id}, eventName, func)`;
 if(rootMethod&&['setUnloadCallback','setReloadCallback'].includes(x.name))call=`Module.SetLifecycleCallback(${id}, ${esc(x.name)}, callback)`;
 let name=({uuidv4:'UuidV4',uuidv7:'UuidV7',dump_utf8:'DumpUtf8',dump_ansi:'DumpAnsi',parse_utf8:'ParseUtf8',parse_ansi:'ParseAnsi'})[x.name]??pas(x.name);
 metadata(`${owner||ctx.side||'function'}.${x.name}`,`${rootMethod?((x.side==='shared'?'SharedApi':'ServerApi')):cname(owner)}.${name}`,`${ret} ${name}(${sigps.join(', ')})`);
 let code=comment(x)+`    public ${stat?'static ':''}${ret} ${name}(${sigps.join(', ')}) => ${call};\n`;
 if(rootMethod)bindingIds.push([name,id]);
 const twin=valueTwins[ret.replace(/\?$/,'')];
 if(twin&&(rootMethod||owner==='ItemGround')&&!x.returns?.type.endsWith('&')) {
  const twinRet=twin+(ret.endsWith('?')?'?':'');
  const twinId=bind('Call',nativeOwner,x.name,fixed.map(p=>p.type),twinRet,variadic);
  if(rootMethod)bindingIds.push([name+'Value',twinId]);
  code+=`    /// <summary>${xml(name)} with the result fields read inside the native module: one bridge round trip, no native handle to dispose.</summary>\n`;
  code+=`    public ${stat?'static ':''}${twinRet} ${name}Value(${sigps.join(', ')}) => ${module}.Invoke<${twinRet}>(${twinId}, ${target}, ${array});\n`;
 }
 if(x.name==='ban')code+='    public void Ban(PlayerId id, string reason) => Ban(id, 0, reason);\n';
 if(x.name==='createNpc')code+='    public NpcId CreateNpc(string name) => CreateNpc(name, NpcInstance.Hero);\n';
 return code;}
const header='// <auto-generated> tools/Scripts/generate-api.mjs; source commit '+source.commit+' </auto-generated>\n#nullable enable\nnamespace GothicOnline.Api;\n\n';
const generatedFiles = new Set();
function writeGenerated(filename, body) {
    const destination = path.join(out, filename);
    if (generatedFiles.has(destination)) throw new Error(`Duplicate generated path: ${filename}`);
    fs.mkdirSync(path.dirname(destination), { recursive: true });
    fs.writeFileSync(destination, header + body.trimEnd() + '\n');
    generatedFiles.add(destination);
}

let classTypes=[];
for(const c of source.classes){const name=c.definition.name,cn=cname(name),service=serviceClasses.includes(name);
 if(name==='NpcAction'){for(const m of c.methods)metadata('NpcAction.'+m.name,'NpcAction.'+pas(m.name),m.declaration);continue;}
 let classes=`/// <summary>${xml(c.definition.description||name)}</summary>\npublic sealed partial class ${cn}${service?'':' : NativeObject'}\n{\n`;
 if(service)classes+=`    private readonly ApiRuntime Module;\n    internal ${cn}(ApiRuntime module) => Module = module;\n`;
 else {classes+=`    internal ${cn}(Server server, GothicOnline.Scripting.GameObject handle) : base(server, handle) { }\n`;classTypes.push([name,cn]);
 let ctors=c.constructors.length?c.constructors: ['Packet','queue'].includes(name)?[{params:[],declaration:''}]:[];
 for(let i=0;i<ctors.length;i++){let ps=parameters(ctors[i],{owner:name,name:'.ctor'});let id=bind('Call','',name,ps.map(p=>p.type),cn);classes+=`    public ${cn}(Server server${ps.length?', ':''}${ps.map(p=>p.type+' '+ident(p.name)).join(', ')}) : base(server, ${id}, [${ps.map(p=>ident(p.name)).join(', ')}]) { }\n`;metadata(`${name}.constructor[${i}]`,cn+'.ctor',ctors[i].declaration);}}
 for(const p of c.properties){if(name==='DamageDescription'&&p.name==='vfx_hit'){metadata(name+'.'+p.name,null,p.returns.type,'client-only');continue;}
 let t=type(p.returns.type,{owner:name,name:p.name},{name:p.name});
 if(name==='Vec2i'&&['width','height'].includes(p.name))t='int';
 if(name==='Sky'&&p.name==='weather')t='Weather';
 let id=bind('Get',service?name:'',p.name,[],t);let readonly=p.read_only||(name==='Packet');
 let setter=readonly?'':` set => Module.InvokeVoid(${bind('Set',service?name:'',p.name,[t],'void')}, ${service?'null':'this'}, [value]);`;
 classes+=comment(p)+`    public ${t} ${pas(p.name)} { get => Module.Invoke<${t}>(${id}, ${service?'null':'this'}, []);${setter} }\n`;metadata(name+'.'+p.name,cn+'.'+pas(p.name),t+(readonly?' { get; }':' { get; set; }'));}
 for(const m of c.methods)classes+=emitMethod(m,name,service);
 writeGenerated(`Objects/${cn}.g.cs`, classes + '}');}
for (const side of ['server', 'shared']) {
    const className = pas(side) + 'Api';
    const declaration = `public sealed partial class ${className}\n{\n`;
    writeGenerated(`${className}.g.cs`, declaration +
        `    internal readonly ApiRuntime Module;\n    internal ${className}(ApiRuntime module) => Module = module;\n}`);
    const categories = new Map();
    for (const fn of source.functions.filter(fn => fn.side === side)) {
        const code = emitMethod(fn, '', false, true);
        categories.set(fn.category, (categories.get(fn.category) ?? '') + code);
    }
    for (const [category, code] of categories) {
        const filename = category.replace(/[^a-z0-9]/gi, '');
        writeGenerated(`Functions/${className}.${filename}.g.cs`, declaration + code + '}');
    }
}
writeGenerated('ApiBindingIds.g.cs', '/// <summary>Native binding ids of root functions, for Operation.Batch (one round trip for many getters).</summary>\ninternal static class ApiBindingIds\n{\n'+bindingIds.map(([n,i])=>`    internal const int ${n} = ${i};\n`).join('')+'}');
writeGenerated('ApiBindingInfo.g.cs', `internal static class ApiBindingInfo\n{\n    internal const string Version = ${esc(source.version)};\n}`);
let events='public sealed partial class ApiEvents\n{\n    private readonly ApiRuntime Module;\n    internal ApiEvents(ApiRuntime module) => Module = module;\n';
for(const e of source.events){let cn=pas(e.name.replace(/^on/,''))+'Event',ps=parameters(e,{name:e.name}),method=pas(e.name);
 // filter: native EventFilter (character ids when the first argument is a player/npc id, throttling for any event).
 const hasCharacter=ps.length>0&&/^(EntityId|PlayerId|NpcId)$/.test(ps[0].type);
 events+=comment(e)+`    public IDisposable ${method}(Action<${cn}> handler, int priority = 9999, EventFilter? filter = null) => Module.Subscribe(${esc(e.name)}, ${ps.length}, handler, (scope, args) => new ${cn}(scope${ps.length?', ':''}${ps.map((p,i)=>`Module.Decode<${p.type}>(args[${i}], scope)`).join(', ')}), priority, filter, ${hasCharacter});\n`;
 let dto=`public sealed class ${cn} : ${e.cancellable?'CancellableApiEvent':'ApiEvent'}\n{\n`;
 dto+=`    internal ${cn}(EventScope scope${ps.length?', ':''}${ps.map(p=>p.type+' '+ident(p.name)).join(', ')}) : base(scope)\n    { ${ps.map(p=>pas(p.name)+' = '+ident(p.name)+';').join(' ')} }\n`;
 for(const p of ps)dto+=`    public ${p.type} ${pas(p.name)} { get; }\n`;
 writeGenerated(`EventPayloads/${cn}.g.cs`, dto + '}');
 metadata('event.'+e.name,'ApiEvents.'+method,ps.map(p=>p.type+' '+p.name).join(', '));
 // Arguments that are records/native value classes can be read inside the module (opt-in per subscription).
 const shape=ps.map(p=>{const base=p.type.replace(/\?$/,'');return valueTwins[base]?projectionOf(valueTwins[base]):records[base]?projectionOf(base):-1;});
 if(shape.some(i=>i>=0))eventShapes.push({event:e.name,method,shape});}
writeGenerated('ApiEvents.g.cs', events + '}');
writeGenerated('ApiEventShapes.g.cs', '/// <summary>Argument shapes for Server.OnRaw: index into the native api_event_shapes table.</summary>\ninternal static class ApiEventShapes\n{\n'+eventShapes.map((s,i)=>`    internal const int ${s.method} = ${i}; // ${s.shape.join(', ')}\n`).join('')+'}');
writeGenerated('ApiConstants.g.cs', 'public sealed partial class ApiConstants\n{\n    private readonly ApiRuntime Module;\n    internal ApiConstants(ApiRuntime module) => Module = module;\n}');
for (const group of source.constants) {
    const category = group.category.replace(/[^a-z0-9]/gi, '');
    const type = group.category === 'General' ? 'bool' : 'int';
    let constants = 'public sealed partial class ApiConstants\n{\n';
    for (const constant of group.elements) {
        const precision = Object.keys(precisionNames).find(name => precisionNames[name] === constant.name);
        const [owner, nativeName] = precision ? constant.name.split('.') : ['', constant.name];
        const name = precision ? 'PrecisionUnit' + precision : constant.name;
        const id = bind('Constant', owner, nativeName, [], type);
        constants += comment(constant) + `    public ${type} ${name} => Module.Invoke<${type}>(${id}, null, []);\n`;
        metadata('constant.' + constant.name, 'ApiConstants.' + name, type);
    }
    writeGenerated(`Constants/ApiConstants.${category}.g.cs`, constants + '}');
}
let enums='';
for(const [name,entries] of Object.entries(enummaps))if(!['WeaponMode','WeaponSkill','MeleeAttack','DisconnectReason'].includes(name))enums+=`public enum ${name} { ${Object.keys(entries).join(', ')} }\n`;
enums+='\ninternal static class ApiEnums\n{\n    internal static readonly Dictionary<Type, Dictionary<string, string>> Names = new()\n    {\n';
for(const [name,entries] of Object.entries(enummaps))enums+=`        [typeof(${name})] = new() { ${Object.entries(entries).map(([a,b])=>`[${esc(a)}] = ${esc(b)}`).join(', ')} },\n`;
writeGenerated('ApiEnums.g.cs', enums + '    };\n}');
let registry='internal static class ApiObjectFactory\n{\n    internal static NativeObject Wrap(string name, Server server, GothicOnline.Scripting.GameObject value) => name switch\n    {\n';
for(const [a,b]of classTypes)registry+=`        ${esc(a)} => new ${b}(server, value),\n`;
registry+='        "table" => new ScriptTable(server, value),\n        "class" => new ScriptClass(server, value),\n        "function" => new ScriptFunction(server, value),\n        "blob" => new Blob(server, value),\n        _ => new ScriptInstance(server, value)\n    };\n}';
writeGenerated('ObjectFactory.g.cs', registry);

for (const directory of [out, ...['Objects', 'Functions', 'EventPayloads', 'Constants'].map(name => path.join(out, name))]) {
    for (const entry of fs.readdirSync(directory, { withFileTypes: true })) {
        if (!entry.isFile() || !entry.name.endsWith('.g.cs')) continue;
        const filename = path.join(directory, entry.name);
        if (!generatedFiles.has(filename) && fs.readFileSync(filename, 'utf8').startsWith('// <auto-generated> tools/Scripts/generate-api.mjs;'))
            fs.unlinkSync(filename);
    }
}
let native='#pragma once\n#include "bindings.h"\ninline constexpr ApiBinding api_bindings[] = {\n';
for(const b of bindings)native+=`    {Operation::${b.op}, ${esc(b.owner)}, ${esc(b.name)}, ${b.min}, ${b.max}, {${b.args.join(', ')}}, ${b.result}, ${b.projection}, ${esc(b.cls)}${b.textMode ? ', BindingTextMode::' + b.textMode : ''}},\n`;
native+='};\ninline constexpr ApiProjection api_projections[] = {\n'+projections.map(p=>`    {${p.array}, ${p.fields.length}, {${p.fields.map(esc).join(', ')}}}, // ${p.key}`).join('\n')+'\n';
native+='};\ninline constexpr ApiEventShape api_event_shapes[] = {\n'+(eventShapes.length?eventShapes:[{event:'',shape:[]}]).map(s=>`    {${esc(s.event)}, ${s.shape.length}, {${s.shape.join(', ')}}},`).join('\n')+'\n';
native+='};\ninline constexpr const char* api_class_names[] = {'+classTypes.map(([n])=>esc(n)).concat('"blob"').join(', ')+'};\n';fs.writeFileSync(path.join(root,'src/Native/bindings.generated.h'),native);
fs.writeFileSync(path.join(root,'src/Bindings/coverage.json'),JSON.stringify({version:source.version,commit:source.commit,counts:{functions:source.functions.length,classes:source.classes.length,events:source.events.length,constants:source.constants.reduce((s,c)=>s+c.elements.length,0),bindings:bindings.length},errata,symbols:coverage},null,2)+'\n');
let report=`# Server/shared API mapping\n\nSource: [official documentation](${source.source}), commit \`${source.commit}\`, target server ${source.version}.\n\n${source.functions.length} functions, ${source.classes.length} classes, ${source.events.length} events, ${source.constants.reduce((s,c)=>s+c.elements.length,0)} constants. ${bindings.length} fixed native binding descriptors.\n\nPublic module entry points: \`server.Api.Server\`, \`server.Api.Shared\`, \`server.Api.Events\`, \`server.Api.Constants\`, \`server.Api.Daedalus\`, \`server.Api.ItemsGround\`, \`server.Api.Sky\`, \`server.Api.Mds\`, \`server.Api.Json\`. Native classes have named constructors, properties and methods in \`GothicOnline.Api\`. All callbacks are synchronous.\n\n## Documentation corrections\n\n| Symbol | Mapping decision |\n|---|---|\n${errata.map(([a,b])=>`| ${a} | ${b} |`).join('\n')}\n\n## Symbols\n\n| Source | C# | Signature | Status |\n|---|---|---|---|\n${coverage.map(c=>`| ${c.symbol} | ${c.target||'—'} | \`${c.signature.replaceAll('|','&#124;')}\` | ${c.status} |`).join('\n')}\n`;
fs.writeFileSync(path.join(root,'docs/api-coverage.md'),report);
console.log(`Generated ${coverage.length} source mappings and ${bindings.length} native bindings.`);
