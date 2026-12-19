# Server/shared API mapping

Source: [official documentation](https://gitlab.com/gothic-online/platform/docs), commit `8d7d1b50c2500764e6a3cebf10bf3c62d8ee865f`, target server 0.4.1.3.

185 functions, 20 classes, 50 events, 128 constants. 623 fixed native binding descriptors.

Public module entry points: `server.Api.Server`, `server.Api.Shared`, `server.Api.Events`, `server.Api.Constants`, `server.Api.Daedalus`, `server.Api.ItemsGround`, `server.Api.Sky`, `server.Api.Mds`, `server.Api.Json`. Native classes have named constructors, properties and methods in `GothicOnline.Api`. All callbacks are synchronous.

## Documentation corrections

| Symbol | Mapping decision |
|---|---|
| DamageDescription.vfx_hit | Excluded: explicitly client-only in the source documentation. |
| ItemGround | Instance wrapper, despite static=true in documentation. |
| Packet.bitsUsed/bytesUsed | Read-only; assigning throws on server 0.3.9.3. |
| Vec2i.width/height | int aliases, verified integer on server 0.3.9.3. |
| Mat4.setScaling | void SetScaling(Vec3 scale); verified on server 0.3.9.3. |
| queue.push | Push(ScriptValue value); verified on server 0.3.9.3. |
| Packet/queue | Added default constructors; verified on server 0.3.9.3. |
| ItemsGround.getById | Nullable as described in the documentation. |
| ban | Optional middle parameter represented by a separate overload. |
| setPlayerWorld | Original three arguments retained; nullable startPointName overload permits the native default. |
| JSON.dump_utf8 / JSON.dump_ansi | The SDK enforces ensureAscii because G2O 0.4.1.3 preserves non-ASCII output with that option. |
| JSON.parse_ansi | The SDK passes UTF-8 text because G2O 0.4.1.3 decodes Unicode escapes to UTF-8 even in this entry point. |
| JSON text | The bridge converts UTF-8 values to and from the configured game code page at the boundary. |
| PerformanceCounter.count / PerformanceCounter.duration | Use long to retain the Squirrel integer range on x64. |
| PrecisionUnit.MILISECONDS | The managed name is Milliseconds. The native spelling is retained for lookup. |

## Symbols

| Source | C# | Signature | Status |
|---|---|---|---|
| Daedalus.index | Daedalus.Index | `int Index(string name)` | mapped |
| Daedalus.symbol | Daedalus.Symbol | `DaedalusSymbol? Symbol(string name)` | mapped |
| Daedalus.instance | Daedalus.Instance | `ScriptTable Instance(string instanceName)` | mapped |
| ItemGround.id | ItemGround.Id | `GroundItemId { get; }` | mapped |
| ItemGround.instance | ItemGround.Instance | `ItemInstance { get; }` | mapped |
| ItemGround.amount | ItemGround.Amount | `int { get; }` | mapped |
| ItemGround.physicsEnabled | ItemGround.PhysicsEnabled | `bool { get; set; }` | mapped |
| ItemGround.world | ItemGround.World | `WorldName { get; }` | mapped |
| ItemGround.virtualWorld | ItemGround.VirtualWorld | `VirtualWorldId { get; set; }` | mapped |
| ItemGround.getPosition | ItemGround.GetPosition | `Vec3 GetPosition()` | mapped |
| ItemGround.setPosition | ItemGround.SetPosition | `void SetPosition(float x, float y, float z)` | mapped |
| ItemGround.getRotation | ItemGround.GetRotation | `Vec3 GetRotation()` | mapped |
| ItemGround.setRotation | ItemGround.SetRotation | `void SetRotation(float x, float y, float z)` | mapped |
| ItemsGround.getById | ItemsGround.GetById | `ItemGround? GetById(GroundItemId itemGroundId)` | mapped |
| ItemsGround.create | ItemsGround.Create | `GroundItemId Create(GroundItemOptions arg)` | mapped |
| ItemsGround.destroy | ItemsGround.Destroy | `void Destroy(GroundItemId itemGroundId)` | mapped |
| NpcAction.onFinished | NpcAction.OnFinished | `void onFinished(int npc_id, bool result)` | mapped |
| NpcAction.onSerialize | NpcAction.OnSerialize | `void onSerialize(instance packet)` | mapped |
| Sky.weather | Sky.Weather | `Weather { get; set; }` | mapped |
| Sky.raining | Sky.Raining | `bool { get; set; }` | mapped |
| Sky.renderLightning | Sky.RenderLightning | `bool { get; set; }` | mapped |
| Sky.windScale | Sky.WindScale | `float { get; set; }` | mapped |
| Sky.dontRain | Sky.DontRain | `bool { get; set; }` | mapped |
| Sky.setRainStartTime | Sky.SetRainStartTime | `void SetRainStartTime(int hour, int min)` | mapped |
| Sky.getRainStartTime | Sky.GetRainStartTime | `ClockTime GetRainStartTime()` | mapped |
| Sky.setRainStopTime | Sky.SetRainStopTime | `void SetRainStopTime(int hour, int min)` | mapped |
| Sky.getRainStopTime | Sky.GetRainStopTime | `ClockTime GetRainStopTime()` | mapped |
| Way.constructor[0] | Way.ctor | `string world, string startWp, string endWp` | mapped |
| Way.start | Way.Start | `WaypointName { get; }` | mapped |
| Way.end | Way.End | `WaypointName { get; }` | mapped |
| Way.getWaypoints | Way.GetWaypoints | `WaypointName[] GetWaypoints()` | mapped |
| Way.getCountWaypoints | Way.GetCountWaypoints | `int GetCountWaypoints()` | mapped |
| Color.constructor[0] | Color.ctor | `` | mapped |
| Color.constructor[1] | Color.ctor | `int r, int g, int b` | mapped |
| Color.constructor[2] | Color.ctor | `int r, int g, int b, int a` | mapped |
| Color.constructor[3] | Color.ctor | `int dword` | mapped |
| Color.r | Color.R | `int { get; set; }` | mapped |
| Color.g | Color.G | `int { get; set; }` | mapped |
| Color.b | Color.B | `int { get; set; }` | mapped |
| Color.a | Color.A | `int { get; set; }` | mapped |
| Color.dword | Color.Dword | `int { get; set; }` | mapped |
| Color.intensity | Color.Intensity | `float { get; set; }` | mapped |
| Color.set | Color.Set | `void Set(int r, int g, int b, int a = 255)` | mapped |
| DamageDescription.flags | DamageDescription.Flags | `int { get; set; }` | mapped |
| DamageDescription.damage | DamageDescription.Damage | `int { get; set; }` | mapped |
| DamageDescription.item_instance | DamageDescription.ItemInstance | `ItemInstance { get; }` | mapped |
| DamageDescription.distance | DamageDescription.Distance | `int { get; set; }` | mapped |
| DamageDescription.spell_id | DamageDescription.SpellId | `int { get; set; }` | mapped |
| DamageDescription.spell_level | DamageDescription.SpellLevel | `int { get; set; }` | mapped |
| DamageDescription.node | DamageDescription.Node | `string { get; set; }` | mapped |
| DamageDescription.vfx_hit | — | `VisualFX&` | client-only |
| Mat3.constructor[0] | Mat3.ctor | `` | mapped |
| Mat3.constructor[1] | Mat3.ctor | `float value` | mapped |
| Mat3.constructor[2] | Mat3.ctor | `Vec3 v0, Vec3 v1, Vec3 v2` | mapped |
| Mat3.makeIdentity | Mat3.MakeIdentity | `void MakeIdentity()` | mapped |
| Mat3.makeZero | Mat3.MakeZero | `void MakeZero()` | mapped |
| Mat3.makeOrthonormal | Mat3.MakeOrthonormal | `void MakeOrthonormal()` | mapped |
| Mat3.isUpper3x3Orthonormal | Mat3.IsUpper3x3Orthonormal | `bool IsUpper3x3Orthonormal()` | mapped |
| Mat3.transpose | Mat3.Transpose | `Mat3 Transpose()` | mapped |
| Mat3.inverse | Mat3.Inverse | `Mat3 Inverse()` | mapped |
| Mat3.rotate | Mat3.Rotate | `Vec3 Rotate(Vec3 vec)` | mapped |
| Mat3.getRightVector | Mat3.GetRightVector | `Vec3 GetRightVector()` | mapped |
| Mat3.setRightVector | Mat3.SetRightVector | `void SetRightVector(Vec3 vec)` | mapped |
| Mat3.getUpVector | Mat3.GetUpVector | `Vec3 GetUpVector()` | mapped |
| Mat3.setUpVector | Mat3.SetUpVector | `void SetUpVector(Vec3 vec)` | mapped |
| Mat3.getAtVector | Mat3.GetAtVector | `Vec3 GetAtVector()` | mapped |
| Mat3.setAtVector | Mat3.SetAtVector | `void SetAtVector(Vec3 vec)` | mapped |
| Mat3.resetRotation | Mat3.ResetRotation | `void ResetRotation()` | mapped |
| Mat3.extractRotation | Mat3.ExtractRotation | `Mat3 ExtractRotation()` | mapped |
| Mat3.extractScaling | Mat3.ExtractScaling | `Vec3 ExtractScaling()` | mapped |
| Mat3.postRotateX | Mat3.PostRotateX | `void PostRotateX(float angle)` | mapped |
| Mat3.postRotateY | Mat3.PostRotateY | `void PostRotateY(float angle)` | mapped |
| Mat3.postRotateZ | Mat3.PostRotateZ | `void PostRotateZ(float angle)` | mapped |
| Mat3.preScale | Mat3.PreScale | `void PreScale(Vec3 scale)` | mapped |
| Mat3.postScale | Mat3.PostScale | `void PostScale(Vec3 scale)` | mapped |
| Mat3.swap | Mat3.Swap | `void Swap(Mat3 mat1, Mat3 mat2)` | mapped |
| Mat4.constructor[0] | Mat4.ctor | `` | mapped |
| Mat4.constructor[1] | Mat4.ctor | `float value` | mapped |
| Mat4.constructor[2] | Mat4.ctor | `Vec4 v0, Vec4 v1, Vec4 v2, Vec4 v3` | mapped |
| Mat4.makeIdentity | Mat4.MakeIdentity | `void MakeIdentity()` | mapped |
| Mat4.makeZero | Mat4.MakeZero | `void MakeZero()` | mapped |
| Mat4.makeOrthonormal | Mat4.MakeOrthonormal | `void MakeOrthonormal()` | mapped |
| Mat4.isUpper3x3Orthonormal | Mat4.IsUpper3x3Orthonormal | `bool IsUpper3x3Orthonormal()` | mapped |
| Mat4.transpose | Mat4.Transpose | `Mat4 Transpose()` | mapped |
| Mat4.inverse | Mat4.Inverse | `Mat4 Inverse()` | mapped |
| Mat4.inverseLinTrafo | Mat4.InverseLinTrafo | `Mat4 InverseLinTrafo()` | mapped |
| Mat4.rotate | Mat4.Rotate | `Vec3 Rotate(Vec3 vec)` | mapped |
| Mat4.getRightVector | Mat4.GetRightVector | `Vec3 GetRightVector()` | mapped |
| Mat4.setRightVector | Mat4.SetRightVector | `void SetRightVector(Vec3 vec)` | mapped |
| Mat4.getAtVector | Mat4.GetAtVector | `Vec3 GetAtVector()` | mapped |
| Mat4.setAtVector | Mat4.SetAtVector | `void SetAtVector(Vec3 vec)` | mapped |
| Mat4.getUpVector | Mat4.GetUpVector | `Vec3 GetUpVector()` | mapped |
| Mat4.setUpVector | Mat4.SetUpVector | `void SetUpVector(Vec3 vec)` | mapped |
| Mat4.getTranslation | Mat4.GetTranslation | `Vec3 GetTranslation()` | mapped |
| Mat4.setTranslation | Mat4.SetTranslation | `void SetTranslation(Vec3 vec)` | mapped |
| Mat4.setScaling | Mat4.SetScaling | `void SetScaling(Vec3 scale)` | mapped |
| Mat4.resetRotation | Mat4.ResetRotation | `void ResetRotation()` | mapped |
| Mat4.extractRotation | Mat4.ExtractRotation | `Mat3 ExtractRotation()` | mapped |
| Mat4.extractScaling | Mat4.ExtractScaling | `Vec3 ExtractScaling()` | mapped |
| Mat4.postRotateX | Mat4.PostRotateX | `void PostRotateX(float angle)` | mapped |
| Mat4.postRotateY | Mat4.PostRotateY | `void PostRotateY(float angle)` | mapped |
| Mat4.postRotateZ | Mat4.PostRotateZ | `void PostRotateZ(float angle)` | mapped |
| Mat4.preScale | Mat4.PreScale | `void PreScale(Vec3 scale)` | mapped |
| Mat4.postScale | Mat4.PostScale | `void PostScale(Vec3 scale)` | mapped |
| Mat4.swap | Mat4.Swap | `void Swap(Mat4 mat1, Mat4 mat2)` | mapped |
| Mat4.lookAt | Mat4.LookAt | `Mat4 LookAt(Vec3 @from, Vec3 to, Vec3 up)` | mapped |
| Mds.id | Mds.Id | `int Id(MdsName mdsName)` | mapped |
| Mds.name | Mds.Name | `string Name(int mdsId)` | mapped |
| Packet.constructor[0] | Packet.ctor | `` | mapped |
| Packet.bitsUsed | Packet.BitsUsed | `int { get; }` | mapped |
| Packet.bytesUsed | Packet.BytesUsed | `int { get; }` | mapped |
| Packet.reset | Packet.Reset | `void Reset()` | mapped |
| Packet.writeBool | Packet.WriteBool | `void WriteBool(bool value)` | mapped |
| Packet.writeInt8 | Packet.WriteInt8 | `void WriteInt8(sbyte value)` | mapped |
| Packet.writeUInt8 | Packet.WriteUInt8 | `void WriteUInt8(byte value)` | mapped |
| Packet.writeInt16 | Packet.WriteInt16 | `void WriteInt16(short value)` | mapped |
| Packet.writeUInt16 | Packet.WriteUInt16 | `void WriteUInt16(ushort value)` | mapped |
| Packet.writeInt32 | Packet.WriteInt32 | `void WriteInt32(int value)` | mapped |
| Packet.writeUInt32 | Packet.WriteUInt32 | `void WriteUInt32(uint value)` | mapped |
| Packet.writeFloat | Packet.WriteFloat | `void WriteFloat(float value)` | mapped |
| Packet.writeString | Packet.WriteString | `void WriteString(string value)` | mapped |
| Packet.writeBlob | Packet.WriteBlob | `void WriteBlob(Blob value)` | mapped |
| Packet.readBool | Packet.ReadBool | `bool ReadBool()` | mapped |
| Packet.readInt8 | Packet.ReadInt8 | `sbyte ReadInt8()` | mapped |
| Packet.readUInt8 | Packet.ReadUInt8 | `byte ReadUInt8()` | mapped |
| Packet.readInt16 | Packet.ReadInt16 | `short ReadInt16()` | mapped |
| Packet.readUInt16 | Packet.ReadUInt16 | `ushort ReadUInt16()` | mapped |
| Packet.readInt32 | Packet.ReadInt32 | `int ReadInt32()` | mapped |
| Packet.readUInt32 | Packet.ReadUInt32 | `uint ReadUInt32()` | mapped |
| Packet.readFloat | Packet.ReadFloat | `float ReadFloat()` | mapped |
| Packet.readString | Packet.ReadString | `string ReadString()` | mapped |
| Packet.readBlob | Packet.ReadBlob | `Blob ReadBlob()` | mapped |
| Packet.send | Packet.Send | `void Send(PlayerId playerid, PacketReliability Reliability)` | mapped |
| Packet.sendStreamed | Packet.SendStreamed | `void SendStreamed(EntityId playerid, PacketReliability Reliability)` | mapped |
| Packet.sendToAll | Packet.SendToAll | `void SendToAll(PacketReliability Reliability)` | mapped |
| Quat.constructor[0] | Quat.ctor | `` | mapped |
| Quat.constructor[1] | Quat.ctor | `float w` | mapped |
| Quat.constructor[2] | Quat.ctor | `float x, float y, float z, float w` | mapped |
| Quat.x | Quat.X | `float { get; set; }` | mapped |
| Quat.y | Quat.Y | `float { get; set; }` | mapped |
| Quat.z | Quat.Z | `float { get; set; }` | mapped |
| Quat.w | Quat.W | `float { get; set; }` | mapped |
| Quat.toMat3 | Quat.ToMat3 | `Mat3 ToMat3()` | mapped |
| Quat.fromMat3 | Quat.FromMat3 | `void FromMat3(Mat3 mat)` | mapped |
| Quat.toMat4 | Quat.ToMat4 | `Mat4 ToMat4()` | mapped |
| Quat.fromMat4 | Quat.FromMat4 | `void FromMat4(Mat4 mat)` | mapped |
| Quat.toEuler | Quat.ToEuler | `Vec3 ToEuler()` | mapped |
| Quat.fromEuler | Quat.FromEuler | `void FromEuler(Vec3 vec)` | mapped |
| Quat.toAxisAngle | Quat.ToAxisAngle | `Vec4 ToAxisAngle()` | mapped |
| Quat.fromAxisAngle | Quat.FromAxisAngle | `void FromAxisAngle(Vec3 axis, float angle)` | mapped |
| Quat.makeIdentity | Quat.MakeIdentity | `void MakeIdentity()` | mapped |
| Quat.isIdentity | Quat.IsIdentity | `bool IsIdentity()` | mapped |
| Quat.len | Quat.Len | `float Len()` | mapped |
| Quat.len2 | Quat.Len2 | `float Len2()` | mapped |
| Quat.lenApprox | Quat.LenApprox | `float LenApprox()` | mapped |
| Quat.normalize | Quat.Normalize | `Quat Normalize()` | mapped |
| Quat.normalizeSafe | Quat.NormalizeSafe | `Quat NormalizeSafe()` | mapped |
| Quat.normalizeApprox | Quat.NormalizeApprox | `Quat NormalizeApprox()` | mapped |
| Quat.set | Quat.Set | `void Set(float x, float y, float z, float w)` | mapped |
| Quat.inverse | Quat.Inverse | `Quat Inverse()` | mapped |
| Quat.conjugate | Quat.Conjugate | `Quat Conjugate()` | mapped |
| Quat.dot | Quat.Dot | `float Dot(Quat quat1, Quat quat2)` | mapped |
| Quat.lerp | Quat.Lerp | `Quat Lerp(float t, Quat q1, Quat q2)` | mapped |
| Quat.slerp | Quat.Slerp | `Quat Slerp(float t, Quat q1, Quat q2)` | mapped |
| Quat.squad | Quat.Squad | `Quat Squad(float t, Quat q1, Quat q2, Quat q3)` | mapped |
| Quat.lookRotation | Quat.LookRotation | `Quat LookRotation(Vec3 forward, Vec3 up)` | mapped |
| Vec2.constructor[0] | Vec2.ctor | `` | mapped |
| Vec2.constructor[1] | Vec2.ctor | `float value` | mapped |
| Vec2.constructor[2] | Vec2.ctor | `float x, float y` | mapped |
| Vec2.x | Vec2.X | `float { get; set; }` | mapped |
| Vec2.y | Vec2.Y | `float { get; set; }` | mapped |
| Vec2.len | Vec2.Len | `float Len()` | mapped |
| Vec2.len2 | Vec2.Len2 | `float Len2()` | mapped |
| Vec2.lenApprox | Vec2.LenApprox | `float LenApprox()` | mapped |
| Vec2.distance | Vec2.Distance | `float Distance(Vec2 vec)` | mapped |
| Vec2.normalize | Vec2.Normalize | `Vec2 Normalize()` | mapped |
| Vec2.normalizeSafe | Vec2.NormalizeSafe | `Vec2 NormalizeSafe()` | mapped |
| Vec2.normalizeApprox | Vec2.NormalizeApprox | `Vec2 NormalizeApprox()` | mapped |
| Vec2.set | Vec2.Set | `void Set(float x, float y)` | mapped |
| Vec2.isEqualEps | Vec2.IsEqualEps | `bool IsEqualEps(Vec2 vec)` | mapped |
| Vec2.abs | Vec2.Abs | `Vec2 Abs()` | mapped |
| Vec2.swap | Vec2.Swap | `void Swap(Vec2 vec1, Vec2 vec2)` | mapped |
| Vec2.min | Vec2.Min | `Vec2 Min(Vec2 vec1, Vec2 vec2)` | mapped |
| Vec2.max | Vec2.Max | `Vec2 Max(Vec2 vec1, Vec2 vec2)` | mapped |
| Vec2.prod | Vec2.Prod | `Vec2 Prod(Vec2 vec1, Vec2 vec2)` | mapped |
| Vec2.dot | Vec2.Dot | `float Dot(Vec2 vec1, Vec2 vec2)` | mapped |
| Vec2.lerp | Vec2.Lerp | `Vec2 Lerp(float t, Vec2 v1, Vec2 v2)` | mapped |
| Vec2i.constructor[0] | Vec2i.ctor | `` | mapped |
| Vec2i.constructor[1] | Vec2i.ctor | `int value` | mapped |
| Vec2i.constructor[2] | Vec2i.ctor | `int x, int y` | mapped |
| Vec2i.x | Vec2i.X | `int { get; set; }` | mapped |
| Vec2i.y | Vec2i.Y | `int { get; set; }` | mapped |
| Vec2i.width | Vec2i.Width | `int { get; set; }` | mapped |
| Vec2i.height | Vec2i.Height | `int { get; set; }` | mapped |
| Vec2i.len | Vec2i.Len | `float Len()` | mapped |
| Vec2i.len2 | Vec2i.Len2 | `int Len2()` | mapped |
| Vec2i.lenApprox | Vec2i.LenApprox | `int LenApprox()` | mapped |
| Vec2i.distance | Vec2i.Distance | `float Distance(Vec2i vec)` | mapped |
| Vec2i.set | Vec2i.Set | `void Set(int x, int y)` | mapped |
| Vec2i.abs | Vec2i.Abs | `Vec2i Abs()` | mapped |
| Vec2i.swap | Vec2i.Swap | `void Swap(Vec2i vec1, Vec2i vec2)` | mapped |
| Vec2i.min | Vec2i.Min | `Vec2i Min(Vec2i vec1, Vec2i vec2)` | mapped |
| Vec2i.max | Vec2i.Max | `Vec2i Max(Vec2i vec1, Vec2i vec2)` | mapped |
| Vec2i.prod | Vec2i.Prod | `Vec2i Prod(Vec2i vec1, Vec2i vec2)` | mapped |
| Vec3.constructor[0] | Vec3.ctor | `` | mapped |
| Vec3.constructor[1] | Vec3.ctor | `float value` | mapped |
| Vec3.constructor[2] | Vec3.ctor | `float x, float y, float z` | mapped |
| Vec3.x | Vec3.X | `float { get; set; }` | mapped |
| Vec3.y | Vec3.Y | `float { get; set; }` | mapped |
| Vec3.z | Vec3.Z | `float { get; set; }` | mapped |
| Vec3.len | Vec3.Len | `float Len()` | mapped |
| Vec3.len2 | Vec3.Len2 | `float Len2()` | mapped |
| Vec3.lenApprox | Vec3.LenApprox | `float LenApprox()` | mapped |
| Vec3.distance | Vec3.Distance | `float Distance(Vec3 vec)` | mapped |
| Vec3.distance2d | Vec3.Distance2d | `float Distance2d(Vec3 vec)` | mapped |
| Vec3.normalize | Vec3.Normalize | `Vec3 Normalize()` | mapped |
| Vec3.normalizeSafe | Vec3.NormalizeSafe | `Vec3 NormalizeSafe()` | mapped |
| Vec3.normalizeApprox | Vec3.NormalizeApprox | `Vec3 NormalizeApprox()` | mapped |
| Vec3.set | Vec3.Set | `void Set(float x, float y, float z)` | mapped |
| Vec3.isEqualEps | Vec3.IsEqualEps | `bool IsEqualEps(Vec3 vec)` | mapped |
| Vec3.abs | Vec3.Abs | `Vec3 Abs()` | mapped |
| Vec3.reflect | Vec3.Reflect | `Vec3 Reflect(Vec3 normal)` | mapped |
| Vec3.swap | Vec3.Swap | `void Swap(Vec3 vec1, Vec3 vec2)` | mapped |
| Vec3.min | Vec3.Min | `Vec3 Min(Vec3 vec1, Vec3 vec2)` | mapped |
| Vec3.max | Vec3.Max | `Vec3 Max(Vec3 vec1, Vec3 vec2)` | mapped |
| Vec3.prod | Vec3.Prod | `Vec3 Prod(Vec3 vec1, Vec3 vec2)` | mapped |
| Vec3.dot | Vec3.Dot | `float Dot(Vec3 vec1, Vec3 vec2)` | mapped |
| Vec3.cross | Vec3.Cross | `Vec3 Cross(Vec3 vec1, Vec3 vec2)` | mapped |
| Vec3.lerp | Vec3.Lerp | `Vec3 Lerp(float t, Vec3 v1, Vec3 v2)` | mapped |
| Vec4.constructor[0] | Vec4.ctor | `` | mapped |
| Vec4.constructor[1] | Vec4.ctor | `float value` | mapped |
| Vec4.constructor[2] | Vec4.ctor | `float x, float y, float z, float w` | mapped |
| Vec4.x | Vec4.X | `float { get; set; }` | mapped |
| Vec4.y | Vec4.Y | `float { get; set; }` | mapped |
| Vec4.z | Vec4.Z | `float { get; set; }` | mapped |
| Vec4.w | Vec4.W | `float { get; set; }` | mapped |
| Vec4.len | Vec4.Len | `float Len()` | mapped |
| Vec4.len2 | Vec4.Len2 | `float Len2()` | mapped |
| Vec4.lenApprox | Vec4.LenApprox | `float LenApprox()` | mapped |
| Vec4.normalize | Vec4.Normalize | `Vec4 Normalize()` | mapped |
| Vec4.normalizeSafe | Vec4.NormalizeSafe | `Vec4 NormalizeSafe()` | mapped |
| Vec4.normalizeApprox | Vec4.NormalizeApprox | `Vec4 NormalizeApprox()` | mapped |
| Vec4.set | Vec4.Set | `void Set(float x, float y, float z, float w)` | mapped |
| Vec4.isEqualEps | Vec4.IsEqualEps | `bool IsEqualEps(Vec4 vec)` | mapped |
| Vec4.abs | Vec4.Abs | `Vec4 Abs()` | mapped |
| Vec4.swap | Vec4.Swap | `void Swap(Vec4 vec1, Vec4 vec2)` | mapped |
| Vec4.min | Vec4.Min | `Vec4 Min(Vec4 vec1, Vec4 vec2)` | mapped |
| Vec4.max | Vec4.Max | `Vec4 Max(Vec4 vec1, Vec4 vec2)` | mapped |
| Vec4.prod | Vec4.Prod | `Vec4 Prod(Vec4 vec1, Vec4 vec2)` | mapped |
| Vec4.dot | Vec4.Dot | `float Dot(Vec4 vec1, Vec4 vec2)` | mapped |
| Vec4.lerp | Vec4.Lerp | `Vec4 Lerp(float t, Vec4 v1, Vec4 v2)` | mapped |
| queue.constructor[0] | ScriptQueue.ctor | `` | mapped |
| queue.len | ScriptQueue.Len | `int Len()` | mapped |
| queue.front | ScriptQueue.Front | `ScriptValue Front()` | mapped |
| queue.back | ScriptQueue.Back | `ScriptValue Back()` | mapped |
| queue.push | ScriptQueue.Push | `void Push(ScriptValue value)` | mapped |
| queue.pop | ScriptQueue.Pop | `ScriptValue Pop()` | mapped |
| queue.clear | ScriptQueue.Clear | `void Clear()` | mapped |
| JSON.dump_utf8 | JsonApi.DumpUtf8 | `string DumpUtf8(ScriptValue value, int indent = -1, int indentChar = 32, bool ensureAscii = false)` | mapped |
| JSON.dump_ansi | JsonApi.DumpAnsi | `string DumpAnsi(ScriptValue value, int indent = -1, int indentChar = 32, bool ensureAscii = false)` | mapped |
| JSON.parse_utf8 | JsonApi.ParseUtf8 | `ScriptValue ParseUtf8(string text)` | mapped |
| JSON.parse_ansi | JsonApi.ParseAnsi | `ScriptValue ParseAnsi(string text)` | mapped |
| PerformanceCounter.constructor[0] | PerformanceCounter.ctor | `PerformanceCounter()` | mapped |
| PerformanceCounter.start | PerformanceCounter.Start | `void Start()` | mapped |
| PerformanceCounter.stop | PerformanceCounter.Stop | `void Stop()` | mapped |
| PerformanceCounter.count | PerformanceCounter.Count | `long Count(PrecisionUnit precision)` | mapped |
| PerformanceCounter.duration | PerformanceCounter.Duration | `long Duration(PrecisionUnit precision)` | mapped |
| function.sendMessageToAll | ServerApi.SendMessageToAll | `void SendMessageToAll(int r, int g, int b, string text)` | mapped |
| function.sendMessageToPlayer | ServerApi.SendMessageToPlayer | `void SendMessageToPlayer(EntityId playerid, int r, int g, int b, string text)` | mapped |
| function.sendPlayerMessageToPlayer | ServerApi.SendPlayerMessageToPlayer | `void SendPlayerMessageToPlayer(EntityId senderid, EntityId receiverid, int r, int g, int b, string text)` | mapped |
| function.sendPlayerMessageToAll | ServerApi.SendPlayerMessageToAll | `void SendPlayerMessageToAll(EntityId senderid, int r, int g, int b, string text)` | mapped |
| function.getServerDescription | ServerApi.GetServerDescription | `string GetServerDescription()` | mapped |
| function.setServerDescription | ServerApi.SetServerDescription | `bool SetServerDescription(string description)` | mapped |
| function.getServerWorld | ServerApi.GetServerWorld | `WorldName GetServerWorld()` | mapped |
| function.setServerWorld | ServerApi.SetServerWorld | `void SetServerWorld(WorldName world)` | mapped |
| function.getServerPublic | ServerApi.GetServerPublic | `bool GetServerPublic()` | mapped |
| function.setServerPublic | ServerApi.SetServerPublic | `void SetServerPublic(bool @public)` | mapped |
| function.getTime | ServerApi.GetTime | `WorldTime GetTime()` | mapped |
| function.setTime | ServerApi.SetTime | `void SetTime(int hour, int min, int day = 0)` | mapped |
| function.getDayLength | ServerApi.GetDayLength | `float GetDayLength()` | mapped |
| function.setDayLength | ServerApi.SetDayLength | `void SetDayLength(float miliseconds)` | mapped |
| function.serverLog | ServerApi.ServerLog | `void ServerLog(string text)` | mapped |
| function.exit | ServerApi.Exit | `void Exit(int exitCode = 0)` | mapped |
| function.createNpc | ServerApi.CreateNpc | `NpcId CreateNpc(string name, NpcInstance instance)` | mapped |
| function.destroyNpc | ServerApi.DestroyNpc | `bool DestroyNpc(NpcId npc_id)` | mapped |
| function.isNpc | ServerApi.IsNpc | `bool IsNpc(NpcId npc_id)` | mapped |
| function.getNpcHostPlayer | ServerApi.GetNpcHostPlayer | `PlayerId? GetNpcHostPlayer(NpcId npc_id)` | mapped |
| function.setNpcHostPlayer | ServerApi.SetNpcHostPlayer | `bool SetNpcHostPlayer(NpcId npc_id, PlayerId? host_id)` | mapped |
| function.clearNpcActions | ServerApi.ClearNpcActions | `void ClearNpcActions(NpcId npc_id)` | mapped |
| function.pushNpcAction | ServerApi.PushNpcAction | `NpcActionId PushNpcAction(NpcId npc_id, NpcAction action)` | mapped |
| function.getNpcActionType | ServerApi.GetNpcActionType | `NpcActionType GetNpcActionType(NpcActionDefinition action)` | mapped |
| function.getNpcAction | ServerApi.GetNpcAction | `NpcActionInfo? GetNpcAction(NpcId npc_id, int index)` | mapped |
| function.getNpcActions | ServerApi.GetNpcActions | `NpcActionEntry[]? GetNpcActions(NpcId npc_id)` | mapped |
| function.getNpcActionsCount | ServerApi.GetNpcActionsCount | `int GetNpcActionsCount(NpcId npc_id)` | mapped |
| function.getNpcLastActionId | ServerApi.GetNpcLastActionId | `NpcActionId GetNpcLastActionId(NpcId npc_id)` | mapped |
| function.isNpcActionFinished | ServerApi.IsNpcActionFinished | `bool IsNpcActionFinished(NpcId npc_id, NpcActionId action_id)` | mapped |
| function.isNpcActionTypeQueued | ServerApi.IsNpcActionTypeQueued | `bool IsNpcActionTypeQueued(NpcId npc_id, NpcActionType action_type)` | mapped |
| function.npcAttackMelee | ServerApi.NpcAttackMelee | `void NpcAttackMelee(NpcId attacker_id, EntityId enemy_id, MeleeAttack attack_type, int combo, bool turn = false)` | mapped |
| function.npcAttackRanged | ServerApi.NpcAttackRanged | `void NpcAttackRanged(NpcId attacker_id, EntityId enemy_id, bool turn = false)` | mapped |
| function.npcSpellCast | ServerApi.NpcSpellCast | `void NpcSpellCast(NpcId attacker_id, EntityId enemy_id, bool turn = false)` | mapped |
| function.npcUseClosestMob | ServerApi.NpcUseClosestMob | `void NpcUseClosestMob(NpcId npc_id, string sceme, int target_state)` | mapped |
| function.kick | ServerApi.Kick | `void Kick(PlayerId id, string reason)` | mapped |
| function.ban | ServerApi.Ban | `void Ban(PlayerId id, int minutes, string reason)` | mapped |
| function.addBan | ServerApi.AddBan | `bool AddBan(BanInfo info)` | mapped |
| function.removeBan | ServerApi.RemoveBan | `int RemoveBan(BanInfo info, bool single = false)` | mapped |
| function.getBans | ServerApi.GetBans | `BanInfo[] GetBans()` | mapped |
| function.spawnPlayer | ServerApi.SpawnPlayer | `void SpawnPlayer(EntityId id)` | mapped |
| function.unspawnPlayer | ServerApi.UnspawnPlayer | `void UnspawnPlayer(EntityId id)` | mapped |
| function.respawnPlayer | ServerApi.RespawnPlayer | `void RespawnPlayer(EntityId id)` | mapped |
| function.isPlayer | ServerApi.IsPlayer | `bool IsPlayer(EntityId id)` | mapped |
| function.isPlayerConnected | ServerApi.IsPlayerConnected | `bool IsPlayerConnected(PlayerId id)` | mapped |
| function.isPlayerSpawned | ServerApi.IsPlayerSpawned | `bool IsPlayerSpawned(EntityId id)` | mapped |
| function.isPlayerDead | ServerApi.IsPlayerDead | `bool IsPlayerDead(EntityId id)` | mapped |
| function.isPlayerUnconscious | ServerApi.IsPlayerUnconscious | `bool IsPlayerUnconscious(EntityId id)` | mapped |
| function.setPlayerRespawnTime | ServerApi.SetPlayerRespawnTime | `void SetPlayerRespawnTime(EntityId id, int respawnTime)` | mapped |
| function.getPlayerRespawnTime | ServerApi.GetPlayerRespawnTime | `int? GetPlayerRespawnTime(EntityId id)` | mapped |
| function.getPlayerPing | ServerApi.GetPlayerPing | `int? GetPlayerPing(PlayerId id)` | mapped |
| function.getPlayerIP | ServerApi.GetPlayerIP | `string GetPlayerIP(PlayerId id)` | mapped |
| function.getPlayerMacAddr | ServerApi.GetPlayerMacAddr | `string GetPlayerMacAddr(PlayerId id)` | mapped |
| function.getPlayerSerial | ServerApi.GetPlayerSerial | `string GetPlayerSerial(PlayerId id)` | mapped |
| function.getPlayerUID | ServerApi.GetPlayerUID | `string GetPlayerUID(PlayerId id)` | mapped |
| function.getPlayerFocus | ServerApi.GetPlayerFocus | `EntityId? GetPlayerFocus(EntityId id)` | mapped |
| function.setPlayerName | ServerApi.SetPlayerName | `bool SetPlayerName(EntityId id, string name)` | mapped |
| function.getPlayerName | ServerApi.GetPlayerName | `string? GetPlayerName(EntityId id)` | mapped |
| function.setPlayerColor | ServerApi.SetPlayerColor | `void SetPlayerColor(EntityId id, int r, int g, int b)` | mapped |
| function.getPlayerColor | ServerApi.GetPlayerColor | `Color? GetPlayerColor(EntityId id)` | mapped |
| function.setPlayerPosition | ServerApi.SetPlayerPosition | `void SetPlayerPosition(EntityId id, float x, float y, float z)` | mapped |
| function.getPlayerPosition | ServerApi.GetPlayerPosition | `Vec3? GetPlayerPosition(EntityId id)` | mapped |
| function.setPlayerAngle | ServerApi.SetPlayerAngle | `void SetPlayerAngle(EntityId id, float angle, bool interpolate = true)` | mapped |
| function.getPlayerAngle | ServerApi.GetPlayerAngle | `float? GetPlayerAngle(EntityId id)` | mapped |
| function.getPlayerAtVector | ServerApi.GetPlayerAtVector | `Vec3? GetPlayerAtVector(EntityId id)` | mapped |
| function.setPlayerCollision | ServerApi.SetPlayerCollision | `void SetPlayerCollision(EntityId id, bool collision)` | mapped |
| function.getPlayerCollision | ServerApi.GetPlayerCollision | `bool? GetPlayerCollision(EntityId id)` | mapped |
| function.setPlayerVisual | ServerApi.SetPlayerVisual | `void SetPlayerVisual(EntityId id, string bodyModel, int bodyTxt, string headModel, int headTxt, int teethTxt = 0, int skinColor = 0, ItemInstance? armorInstance = null)` | mapped |
| function.getPlayerVisual | ServerApi.GetPlayerVisual | `PlayerVisual? GetPlayerVisual(EntityId id)` | mapped |
| function.setPlayerFatness | ServerApi.SetPlayerFatness | `void SetPlayerFatness(EntityId id, float fatness)` | mapped |
| function.getPlayerFatness | ServerApi.GetPlayerFatness | `float? GetPlayerFatness(EntityId id)` | mapped |
| function.setPlayerScale | ServerApi.SetPlayerScale | `void SetPlayerScale(EntityId id, float x, float y, float z)` | mapped |
| function.getPlayerScale | ServerApi.GetPlayerScale | `Scale3? GetPlayerScale(EntityId id)` | mapped |
| function.setPlayerInstance | ServerApi.SetPlayerInstance | `void SetPlayerInstance(EntityId id, NpcInstance instance)` | mapped |
| function.getPlayerInstance | ServerApi.GetPlayerInstance | `NpcInstance? GetPlayerInstance(EntityId id)` | mapped |
| function.setPlayerHealth | ServerApi.SetPlayerHealth | `void SetPlayerHealth(EntityId id, int the)` | mapped |
| function.getPlayerHealth | ServerApi.GetPlayerHealth | `int? GetPlayerHealth(EntityId id)` | mapped |
| function.setPlayerMaxHealth | ServerApi.SetPlayerMaxHealth | `void SetPlayerMaxHealth(EntityId id, int maxHealth)` | mapped |
| function.getPlayerMaxHealth | ServerApi.GetPlayerMaxHealth | `int? GetPlayerMaxHealth(EntityId id)` | mapped |
| function.setPlayerMana | ServerApi.SetPlayerMana | `void SetPlayerMana(EntityId id, int mana)` | mapped |
| function.getPlayerMana | ServerApi.GetPlayerMana | `int? GetPlayerMana(EntityId id)` | mapped |
| function.setPlayerMaxMana | ServerApi.SetPlayerMaxMana | `void SetPlayerMaxMana(EntityId id, int maxMana)` | mapped |
| function.getPlayerMaxMana | ServerApi.GetPlayerMaxMana | `int? GetPlayerMaxMana(EntityId id)` | mapped |
| function.setPlayerStrength | ServerApi.SetPlayerStrength | `void SetPlayerStrength(EntityId id, int the)` | mapped |
| function.getPlayerStrength | ServerApi.GetPlayerStrength | `int? GetPlayerStrength(EntityId id)` | mapped |
| function.setPlayerDexterity | ServerApi.SetPlayerDexterity | `void SetPlayerDexterity(EntityId id, int dexterity)` | mapped |
| function.getPlayerDexterity | ServerApi.GetPlayerDexterity | `int? GetPlayerDexterity(EntityId id)` | mapped |
| function.setPlayerMagicLevel | ServerApi.SetPlayerMagicLevel | `void SetPlayerMagicLevel(EntityId id, int magicLevel)` | mapped |
| function.getPlayerMagicLevel | ServerApi.GetPlayerMagicLevel | `int? GetPlayerMagicLevel(EntityId id)` | mapped |
| function.setPlayerWeaponMode | ServerApi.SetPlayerWeaponMode | `void SetPlayerWeaponMode(EntityId id, WeaponMode weaponMode)` | mapped |
| function.getPlayerWeaponMode | ServerApi.GetPlayerWeaponMode | `WeaponMode GetPlayerWeaponMode(EntityId id)` | mapped |
| function.setPlayerSkillWeapon | ServerApi.SetPlayerSkillWeapon | `void SetPlayerSkillWeapon(EntityId id, WeaponSkill skillId, int percentage)` | mapped |
| function.getPlayerSkillWeapon | ServerApi.GetPlayerSkillWeapon | `int? GetPlayerSkillWeapon(EntityId id, WeaponSkill skillId)` | mapped |
| function.getPlayerProtection | ServerApi.GetPlayerProtection | `int? GetPlayerProtection(EntityId id, DamageType damageType)` | mapped |
| function.getPlayerChunk | ServerApi.GetPlayerChunk | `Vec2i? GetPlayerChunk(EntityId id)` | mapped |
| function.setPlayerWorld | ServerApi.SetPlayerWorld | `void SetPlayerWorld(EntityId id, WorldName world, WaypointName startPointName)` | mapped |
| function.getPlayerWorld | ServerApi.GetPlayerWorld | `WorldName? GetPlayerWorld(EntityId id)` | mapped |
| function.setPlayerVirtualWorld | ServerApi.SetPlayerVirtualWorld | `void SetPlayerVirtualWorld(EntityId id, VirtualWorldId virtualWorld)` | mapped |
| function.getPlayerVirtualWorld | ServerApi.GetPlayerVirtualWorld | `VirtualWorldId? GetPlayerVirtualWorld(EntityId id)` | mapped |
| function.setPlayerTalent | ServerApi.SetPlayerTalent | `void SetPlayerTalent(EntityId id, Talent talentId, int talentValue)` | mapped |
| function.getPlayerTalent | ServerApi.GetPlayerTalent | `int? GetPlayerTalent(EntityId id, Talent talentId)` | mapped |
| function.getPlayerOverlays | ServerApi.GetPlayerOverlays | `MdsName[]? GetPlayerOverlays(EntityId id)` | mapped |
| function.applyPlayerOverlay | ServerApi.ApplyPlayerOverlay | `bool ApplyPlayerOverlay(EntityId id, MdsName overlay)` | mapped |
| function.removePlayerOverlay | ServerApi.RemovePlayerOverlay | `bool RemovePlayerOverlay(EntityId id, MdsName overlay)` | mapped |
| function.playAni | ServerApi.PlayAni | `void PlayAni(EntityId id, AnimationName aniName)` | mapped |
| function.stopAni | ServerApi.StopAni | `void StopAni(EntityId id, AnimationName aniName)` | mapped |
| function.fadeOutAni | ServerApi.FadeOutAni | `void FadeOutAni(EntityId id, AnimationName aniName)` | mapped |
| function.getPlayerAni | ServerApi.GetPlayerAni | `AnimationName? GetPlayerAni(EntityId id)` | mapped |
| function.getPlayerAniId | ServerApi.GetPlayerAniId | `int? GetPlayerAniId(EntityId id)` | mapped |
| function.playFaceAni | ServerApi.PlayFaceAni | `void PlayFaceAni(EntityId id, AnimationName aniName)` | mapped |
| function.stopFaceAni | ServerApi.StopFaceAni | `void StopFaceAni(EntityId id, AnimationName aniName)` | mapped |
| function.getPlayerFaceAnis | ServerApi.GetPlayerFaceAnis | `FaceAnimation[] GetPlayerFaceAnis(EntityId id)` | mapped |
| function.getPlayerArmor | ServerApi.GetPlayerArmor | `ItemInstance? GetPlayerArmor(EntityId id)` | mapped |
| function.getPlayerMeleeWeapon | ServerApi.GetPlayerMeleeWeapon | `ItemInstance? GetPlayerMeleeWeapon(EntityId id)` | mapped |
| function.getPlayerRangedWeapon | ServerApi.GetPlayerRangedWeapon | `ItemInstance? GetPlayerRangedWeapon(EntityId id)` | mapped |
| function.getPlayerHelmet | ServerApi.GetPlayerHelmet | `ItemInstance? GetPlayerHelmet(EntityId id)` | mapped |
| function.getPlayerShield | ServerApi.GetPlayerShield | `ItemInstance? GetPlayerShield(EntityId id)` | mapped |
| function.getPlayerAmulet | ServerApi.GetPlayerAmulet | `ItemInstance? GetPlayerAmulet(EntityId id)` | mapped |
| function.getPlayerRing | ServerApi.GetPlayerRing | `ItemInstance? GetPlayerRing(EntityId id, Hand handId)` | mapped |
| function.getPlayerBelt | ServerApi.GetPlayerBelt | `ItemInstance? GetPlayerBelt(EntityId id)` | mapped |
| function.getPlayerSpell | ServerApi.GetPlayerSpell | `ItemInstance? GetPlayerSpell(EntityId id, int slotId)` | mapped |
| function.equipItem | ServerApi.EquipItem | `void EquipItem(EntityId id, ItemInstance instance, int slotId = -1)` | mapped |
| function.unequipItem | ServerApi.UnequipItem | `void UnequipItem(EntityId id, ItemInstance instance)` | mapped |
| function.useItem | ServerApi.UseItem | `void UseItem(EntityId id, ItemInstance instance)` | mapped |
| function.useItemToState | ServerApi.UseItemToState | `void UseItemToState(EntityId id, ItemInstance instance, int state)` | mapped |
| function.giveItem | ServerApi.GiveItem | `void GiveItem(EntityId id, ItemInstance instance, int amount)` | mapped |
| function.removeItem | ServerApi.RemoveItem | `void RemoveItem(EntityId id, ItemInstance instance, int amount)` | mapped |
| function.setPlayerInvisible | ServerApi.SetPlayerInvisible | `void SetPlayerInvisible(EntityId id, bool toggle)` | mapped |
| function.getPlayerInvisible | ServerApi.GetPlayerInvisible | `bool? GetPlayerInvisible(EntityId id)` | mapped |
| function.getPlayerCameraPosition | ServerApi.GetPlayerCameraPosition | `Vec3? GetPlayerCameraPosition(EntityId id)` | mapped |
| function.getPlayerContext | ServerApi.GetPlayerContext | `int? GetPlayerContext(EntityId id, PlayerContext type)` | mapped |
| function.setPlayerContext | ServerApi.SetPlayerContext | `void SetPlayerContext(EntityId id, PlayerContext type, int value)` | mapped |
| function.getPlayerStreamRadius | ServerApi.GetPlayerStreamRadius | `int? GetPlayerStreamRadius(EntityId id)` | mapped |
| function.setPlayerStreamRadius | ServerApi.SetPlayerStreamRadius | `void SetPlayerStreamRadius(EntityId id, int radius)` | mapped |
| function.drawWeapon | ServerApi.DrawWeapon | `void DrawWeapon(EntityId id, WeaponMode weaponMode)` | mapped |
| function.removeWeapon | ServerApi.RemoveWeapon | `void RemoveWeapon(EntityId id)` | mapped |
| function.readySpell | ServerApi.ReadySpell | `void ReadySpell(EntityId id, int slotId, int manaInvested)` | mapped |
| function.unreadySpell | ServerApi.UnreadySpell | `void UnreadySpell(EntityId id)` | mapped |
| function.hitPlayer | ServerApi.HitPlayer | `bool HitPlayer(EntityId attackerId, EntityId victimId)` | mapped |
| function.findNearbyPlayers2d | ServerApi.FindNearbyPlayers2d | `EntityId[] FindNearbyPlayers2d(Vec3 position, int radius, WorldName world, VirtualWorldId virtual_world = default)` | mapped |
| function.findNearbyPlayers3d | ServerApi.FindNearbyPlayers3d | `EntityId[] FindNearbyPlayers3d(Vec3 position, int radius, WorldName world, VirtualWorldId virtual_world = default)` | mapped |
| function.getStreamedPlayersByPlayer | ServerApi.GetStreamedPlayersByPlayer | `EntityId[] GetStreamedPlayersByPlayer(EntityId id)` | mapped |
| function.getSpawnedPlayersForPlayer | ServerApi.GetSpawnedPlayersForPlayer | `EntityId[] GetSpawnedPlayersForPlayer(EntityId id)` | mapped |
| function.getWaypoint | ServerApi.GetWaypoint | `Vec3 GetWaypoint(WorldName world, WaypointName name)` | mapped |
| function.getNearestWaypoint | ServerApi.GetNearestWaypoint | `WaypointInfo GetNearestWaypoint(WorldName world, int x, int y, int z, float distance = -1f)` | mapped |
| function.addEvent | SharedApi.AddEvent | `bool AddEvent(string eventName)` | mapped |
| function.removeEvent | SharedApi.RemoveEvent | `void RemoveEvent(string eventName)` | mapped |
| function.getEvents | SharedApi.GetEvents | `string[] GetEvents()` | mapped |
| function.toggleEvent | SharedApi.ToggleEvent | `void ToggleEvent(string eventName, bool toggle)` | mapped |
| function.callEvent | SharedApi.CallEvent | `bool CallEvent(string eventName, params ScriptValue[] arguments)` | mapped |
| function.addEventHandler | SharedApi.AddEventHandler | `bool AddEventHandler(string eventName, ScriptFunction func, int priority = 9999)` | mapped |
| function.removeEventHandler | SharedApi.RemoveEventHandler | `bool RemoveEventHandler(string eventName, ScriptFunction func)` | mapped |
| function.cancelEvent | SharedApi.CancelEvent | `void CancelEvent()` | mapped |
| function.eventValue | SharedApi.EventValue | `void EventValue(int eventValue)` | mapped |
| function.isEventCancelled | SharedApi.IsEventCancelled | `bool IsEventCancelled()` | mapped |
| function.isEventToggled | SharedApi.IsEventToggled | `bool IsEventToggled(string eventName)` | mapped |
| function.getMaxSlots | SharedApi.GetMaxSlots | `int GetMaxSlots()` | mapped |
| function.getOnlinePlayers | SharedApi.GetOnlinePlayers | `PlayerId[] GetOnlinePlayers()` | mapped |
| function.getPlayersCount | SharedApi.GetPlayersCount | `int GetPlayersCount()` | mapped |
| function.getHostname | SharedApi.GetHostname | `string GetHostname()` | mapped |
| function.md5 | SharedApi.Md5 | `string Md5(string input)` | mapped |
| function.sha1 | SharedApi.Sha1 | `string Sha1(string input)` | mapped |
| function.sha256 | SharedApi.Sha256 | `string Sha256(string input)` | mapped |
| function.sha384 | SharedApi.Sha384 | `string Sha384(string input)` | mapped |
| function.sha512 | SharedApi.Sha512 | `string Sha512(string input)` | mapped |
| function.xxh32 | SharedApi.Xxh32 | `string Xxh32(string input)` | mapped |
| function.xxh64 | SharedApi.Xxh64 | `string Xxh64(string input)` | mapped |
| function.getDistance3d | SharedApi.GetDistance3d | `float GetDistance3d(float x1, float y1, float z1, float x2, float y2, float z2)` | mapped |
| function.getDistance2d | SharedApi.GetDistance2d | `float GetDistance2d(float x1, float y1, float x2, float y2)` | mapped |
| function.getVectorAngle | SharedApi.GetVectorAngle | `float GetVectorAngle(float x1, float y1, float x2, float y2)` | mapped |
| function.positionToChunkIndex | SharedApi.PositionToChunkIndex | `Vec2i PositionToChunkIndex(Vec3 position)` | mapped |
| function.setUnloadCallback | SharedApi.SetUnloadCallback | `void SetUnloadCallback(ScriptFunction callback)` | mapped |
| function.setReloadCallback | SharedApi.SetReloadCallback | `void SetReloadCallback(ScriptFunction callback)` | mapped |
| function.setTimer | SharedApi.SetTimer | `TimerId? SetTimer(ScriptFunction func, int interval, int excecuteTimes, params ScriptValue[] args)` | mapped |
| function.killTimer | SharedApi.KillTimer | `void KillTimer(TimerId timerId)` | mapped |
| function.setTimerInterval | SharedApi.SetTimerInterval | `void SetTimerInterval(TimerId timerId, int interval)` | mapped |
| function.getTimerInterval | SharedApi.GetTimerInterval | `int GetTimerInterval(TimerId timerId)` | mapped |
| function.setTimerExecuteTimes | SharedApi.SetTimerExecuteTimes | `void SetTimerExecuteTimes(TimerId timerId, int excecuteTimes)` | mapped |
| function.getTimerExecuteTimes | SharedApi.GetTimerExecuteTimes | `int GetTimerExecuteTimes(TimerId timerId)` | mapped |
| function.getTickCount | SharedApi.GetTickCount | `int GetTickCount()` | mapped |
| function.rgbToHex | SharedApi.RgbToHex | `string RgbToHex(int r, int g, int b)` | mapped |
| function.hexToRgb | SharedApi.HexToRgb | `Color HexToRgb(string hex)` | mapped |
| function.sscanf | SharedApi.Sscanf | `ScriptValue[]? Sscanf(string format, string text)` | mapped |
| function.wildcardMatch | SharedApi.WildcardMatch | `bool WildcardMatch(string pattern, string text)` | mapped |
| function.uuidv4 | SharedApi.UuidV4 | `string UuidV4()` | mapped |
| function.uuidv7 | SharedApi.UuidV7 | `string UuidV7()` | mapped |
| event.onInit | ApiEvents.OnInit | `` | mapped |
| event.onExit | ApiEvents.OnExit | `` | mapped |
| event.onPacket | ApiEvents.OnPacket | `PlayerId playerid, Packet packet` | mapped |
| event.onTick | ApiEvents.OnTick | `` | mapped |
| event.onBan | ApiEvents.OnBan | `BanInfo ban` | mapped |
| event.onUnban | ApiEvents.OnUnban | `BanInfo ban` | mapped |
| event.onTime | ApiEvents.OnTime | `int day, int hour, int min` | mapped |
| event.onPlayerCommand | ApiEvents.OnPlayerCommand | `PlayerId playerid, string command, string params` | mapped |
| event.onPlayerMessage | ApiEvents.OnPlayerMessage | `PlayerId playerid, string message` | mapped |
| event.onPlayerJoin | ApiEvents.OnPlayerJoin | `PlayerId playerid` | mapped |
| event.onPlayerDisconnect | ApiEvents.OnPlayerDisconnect | `PlayerId playerid, DisconnectReason reason` | mapped |
| event.onPlayerSpawnForPlayer | ApiEvents.OnPlayerSpawnForPlayer | `EntityId playerid, EntityId spawnid` | mapped |
| event.onPlayerUnspawnForPlayer | ApiEvents.OnPlayerUnspawnForPlayer | `EntityId playerid, EntityId spawnid` | mapped |
| event.onPlayerRespawn | ApiEvents.OnPlayerRespawn | `EntityId playerid` | mapped |
| event.onPlayerDead | ApiEvents.OnPlayerDead | `EntityId playerid, EntityId? killerid` | mapped |
| event.onPlayerDamage | ApiEvents.OnPlayerDamage | `EntityId playerid, EntityId? killerid, DamageDescription description` | mapped |
| event.onPlayerEquipArmor | ApiEvents.OnPlayerEquipArmor | `EntityId playerid, ItemInstance? instance` | mapped |
| event.onPlayerEquipMeleeWeapon | ApiEvents.OnPlayerEquipMeleeWeapon | `EntityId playerid, ItemInstance? instance` | mapped |
| event.onPlayerEquipRangedWeapon | ApiEvents.OnPlayerEquipRangedWeapon | `EntityId playerid, ItemInstance? instance` | mapped |
| event.onPlayerEquipShield | ApiEvents.OnPlayerEquipShield | `EntityId playerid, ItemInstance? instance` | mapped |
| event.onPlayerEquipHelmet | ApiEvents.OnPlayerEquipHelmet | `EntityId playerid, ItemInstance? instance` | mapped |
| event.onPlayerEquipHandItem | ApiEvents.OnPlayerEquipHandItem | `EntityId playerid, Hand hand, ItemInstance? instance` | mapped |
| event.onPlayerEquipAmulet | ApiEvents.OnPlayerEquipAmulet | `EntityId playerid, ItemInstance? instance` | mapped |
| event.onPlayerEquipRing | ApiEvents.OnPlayerEquipRing | `EntityId playerid, Hand handId, ItemInstance? instance` | mapped |
| event.onPlayerEquipBelt | ApiEvents.OnPlayerEquipBelt | `EntityId playerid, ItemInstance? instance` | mapped |
| event.onPlayerEquipSpell | ApiEvents.OnPlayerEquipSpell | `EntityId playerid, int slotId, ItemInstance? instance` | mapped |
| event.onPlayerChangeHealth | ApiEvents.OnPlayerChangeHealth | `EntityId playerid, int oldHP, int newHP` | mapped |
| event.onPlayerChangeMaxHealth | ApiEvents.OnPlayerChangeMaxHealth | `EntityId playerid, int oldMaxHP, int newMaxHP` | mapped |
| event.onPlayerChangeMana | ApiEvents.OnPlayerChangeMana | `EntityId playerid, int previous, int current` | mapped |
| event.onPlayerChangeMaxMana | ApiEvents.OnPlayerChangeMaxMana | `EntityId playerid, int previous, int current` | mapped |
| event.onPlayerChangeWeaponMode | ApiEvents.OnPlayerChangeWeaponMode | `EntityId playerid, WeaponMode oldWeaponMode, WeaponMode newWeaponMode` | mapped |
| event.onPlayerToggleFaceAni | ApiEvents.OnPlayerToggleFaceAni | `EntityId playerid, AnimationName aniName, bool toggle` | mapped |
| event.onPlayerChangeFocus | ApiEvents.OnPlayerChangeFocus | `EntityId playerid, EntityId? oldFocusId, EntityId? newFocusId` | mapped |
| event.onPlayerChangeColor | ApiEvents.OnPlayerChangeColor | `EntityId playerid, int r, int g, int b` | mapped |
| event.onPlayerChangeChunk | ApiEvents.OnPlayerChangeChunk | `EntityId playerid, Vec2i chunk_index` | mapped |
| event.onPlayerEnterWorld | ApiEvents.OnPlayerEnterWorld | `EntityId playerid, WorldName world` | mapped |
| event.onPlayerChangeWorld | ApiEvents.OnPlayerChangeWorld | `EntityId playerid, WorldName world, WaypointName waypoint` | mapped |
| event.onPlayerTakeItem | ApiEvents.OnPlayerTakeItem | `EntityId playerid, ItemGround itemGround` | mapped |
| event.onPlayerDropItem | ApiEvents.OnPlayerDropItem | `EntityId playerid, ItemGround itemGround` | mapped |
| event.onPlayerSpellSetup | ApiEvents.OnPlayerSpellSetup | `EntityId playerid, ItemInstance? instance` | mapped |
| event.onPlayerSpellCast | ApiEvents.OnPlayerSpellCast | `EntityId playerid, ItemInstance? instance, int spellLevel` | mapped |
| event.onPlayerMobInteract | ApiEvents.OnPlayerMobInteract | `EntityId playerid, int from, int to` | mapped |
| event.onPlayerShot | ApiEvents.OnPlayerShot | `EntityId playerid, ItemInstance? munition` | mapped |
| event.onPlayerTeleport | ApiEvents.OnPlayerTeleport | `EntityId playerid, string vobName` | mapped |
| event.onPlayerUseCheat | ApiEvents.OnPlayerUseCheat | `EntityId playerid, int type` | mapped |
| event.onNpcCreated | ApiEvents.OnNpcCreated | `NpcId npc_id` | mapped |
| event.onNpcDestroyed | ApiEvents.OnNpcDestroyed | `NpcId npc_id` | mapped |
| event.onNpcChangeHostPlayer | ApiEvents.OnNpcChangeHostPlayer | `NpcId npc_id, PlayerId? current_id, PlayerId? previous_id` | mapped |
| event.onNpcActionSent | ApiEvents.OnNpcActionSent | `NpcId npc_id, NpcActionType action_type, NpcActionId action_id` | mapped |
| event.onNpcActionFinished | ApiEvents.OnNpcActionFinished | `NpcId npc_id, NpcActionType action_type, NpcActionId action_id, bool result` | mapped |
| constant.AC_SPEED_HACK | ApiConstants.AC_SPEED_HACK | `int` | mapped |
| constant.DISCONNECTED | ApiConstants.DISCONNECTED | `int` | mapped |
| constant.LOST_CONNECTION | ApiConstants.LOST_CONNECTION | `int` | mapped |
| constant.HAS_CRASHED | ApiConstants.HAS_CRASHED | `int` | mapped |
| constant.ACTION_CLEAR_QUEUE | ApiConstants.ACTION_CLEAR_QUEUE | `int` | mapped |
| constant.ACTION_APPLY_OVERLAY | ApiConstants.ACTION_APPLY_OVERLAY | `int` | mapped |
| constant.ACTION_REMOVE_OVERLAY | ApiConstants.ACTION_REMOVE_OVERLAY | `int` | mapped |
| constant.ACTION_PLAY_ANI | ApiConstants.ACTION_PLAY_ANI | `int` | mapped |
| constant.ACTION_STOP_ANI | ApiConstants.ACTION_STOP_ANI | `int` | mapped |
| constant.ACTION_EQUIP_ITEM | ApiConstants.ACTION_EQUIP_ITEM | `int` | mapped |
| constant.ACTION_UNEQUIP_ITEM | ApiConstants.ACTION_UNEQUIP_ITEM | `int` | mapped |
| constant.ACTION_WEAPON_MODE | ApiConstants.ACTION_WEAPON_MODE | `int` | mapped |
| constant.ACTION_DRAW_WEAPON | ApiConstants.ACTION_DRAW_WEAPON | `int` | mapped |
| constant.ACTION_REMOVE_WEAPON | ApiConstants.ACTION_REMOVE_WEAPON | `int` | mapped |
| constant.ACTION_USE_ITEM | ApiConstants.ACTION_USE_ITEM | `int` | mapped |
| constant.ACTION_USE_ITEM_TO_STATE | ApiConstants.ACTION_USE_ITEM_TO_STATE | `int` | mapped |
| constant.ACTION_READY_SPELL | ApiConstants.ACTION_READY_SPELL | `int` | mapped |
| constant.ACTION_UNREADY_SPELL | ApiConstants.ACTION_UNREADY_SPELL | `int` | mapped |
| constant.ACTION_ATTACK_MELEE_WEAPON | ApiConstants.ACTION_ATTACK_MELEE_WEAPON | `int` | mapped |
| constant.ACTION_ATTACK_RANGED_WEAPON | ApiConstants.ACTION_ATTACK_RANGED_WEAPON | `int` | mapped |
| constant.ACTION_SPELL_CAST | ApiConstants.ACTION_SPELL_CAST | `int` | mapped |
| constant.ACTION_USE_MOB_SCHEME | ApiConstants.ACTION_USE_MOB_SCHEME | `int` | mapped |
| constant.ACTION_SHOOT_AT | ApiConstants.ACTION_SHOOT_AT | `int` | mapped |
| constant.ACTION_START_AIM_AT | ApiConstants.ACTION_START_AIM_AT | `int` | mapped |
| constant.ACTION_STOP_AIM_AT | ApiConstants.ACTION_STOP_AIM_AT | `int` | mapped |
| constant.ACTION_SCRIPT | ApiConstants.ACTION_SCRIPT | `int` | mapped |
| constant.ATTACK_RUN | ApiConstants.ATTACK_RUN | `int` | mapped |
| constant.ATTACK_FORWARD | ApiConstants.ATTACK_FORWARD | `int` | mapped |
| constant.ATTACK_LEFT | ApiConstants.ATTACK_LEFT | `int` | mapped |
| constant.ATTACK_RIGHT | ApiConstants.ATTACK_RIGHT | `int` | mapped |
| constant.DAMAGE_CTX | ApiConstants.DAMAGE_CTX | `int` | mapped |
| constant.EQUIPMENT_CTX | ApiConstants.EQUIPMENT_CTX | `int` | mapped |
| constant.DAMAGE_UNKNOWN | ApiConstants.DAMAGE_UNKNOWN | `int` | mapped |
| constant.DAMAGE_BARRIER | ApiConstants.DAMAGE_BARRIER | `int` | mapped |
| constant.DAMAGE_BLUNT | ApiConstants.DAMAGE_BLUNT | `int` | mapped |
| constant.DAMAGE_EDGE | ApiConstants.DAMAGE_EDGE | `int` | mapped |
| constant.DAMAGE_FIRE | ApiConstants.DAMAGE_FIRE | `int` | mapped |
| constant.DAMAGE_FLY | ApiConstants.DAMAGE_FLY | `int` | mapped |
| constant.DAMAGE_MAGIC | ApiConstants.DAMAGE_MAGIC | `int` | mapped |
| constant.DAMAGE_POINT | ApiConstants.DAMAGE_POINT | `int` | mapped |
| constant.DAMAGE_FALL | ApiConstants.DAMAGE_FALL | `int` | mapped |
| constant.DEBUG_MODE | ApiConstants.DEBUG_MODE | `bool` | mapped |
| constant.CLIENT_SIDE | ApiConstants.CLIENT_SIDE | `bool` | mapped |
| constant.SERVER_SIDE | ApiConstants.SERVER_SIDE | `bool` | mapped |
| constant.CHUNK_SIZE | ApiConstants.CHUNK_SIZE | `int` | mapped |
| constant.HAND_LEFT | ApiConstants.HAND_LEFT | `int` | mapped |
| constant.HAND_RIGHT | ApiConstants.HAND_RIGHT | `int` | mapped |
| constant.ITEM_CAT_NONE | ApiConstants.ITEM_CAT_NONE | `int` | mapped |
| constant.ITEM_CAT_NF | ApiConstants.ITEM_CAT_NF | `int` | mapped |
| constant.ITEM_CAT_FF | ApiConstants.ITEM_CAT_FF | `int` | mapped |
| constant.ITEM_CAT_MUN | ApiConstants.ITEM_CAT_MUN | `int` | mapped |
| constant.ITEM_CAT_ARMOR | ApiConstants.ITEM_CAT_ARMOR | `int` | mapped |
| constant.ITEM_CAT_FOOD | ApiConstants.ITEM_CAT_FOOD | `int` | mapped |
| constant.ITEM_CAT_DOCS | ApiConstants.ITEM_CAT_DOCS | `int` | mapped |
| constant.ITEM_CAT_POTION | ApiConstants.ITEM_CAT_POTION | `int` | mapped |
| constant.ITEM_CAT_LIGHT | ApiConstants.ITEM_CAT_LIGHT | `int` | mapped |
| constant.ITEM_CAT_RUNE | ApiConstants.ITEM_CAT_RUNE | `int` | mapped |
| constant.ITEM_CAT_MAGIC | ApiConstants.ITEM_CAT_MAGIC | `int` | mapped |
| constant.ITEM_FLAG_DAG | ApiConstants.ITEM_FLAG_DAG | `int` | mapped |
| constant.ITEM_FLAG_SWD | ApiConstants.ITEM_FLAG_SWD | `int` | mapped |
| constant.ITEM_FLAG_AXE | ApiConstants.ITEM_FLAG_AXE | `int` | mapped |
| constant.ITEM_FLAG_2HD_SWD | ApiConstants.ITEM_FLAG_2HD_SWD | `int` | mapped |
| constant.ITEM_FLAG_2HD_AXE | ApiConstants.ITEM_FLAG_2HD_AXE | `int` | mapped |
| constant.ITEM_FLAG_SHIELD | ApiConstants.ITEM_FLAG_SHIELD | `int` | mapped |
| constant.ITEM_FLAG_BOW | ApiConstants.ITEM_FLAG_BOW | `int` | mapped |
| constant.ITEM_FLAG_CROSSBOW | ApiConstants.ITEM_FLAG_CROSSBOW | `int` | mapped |
| constant.ITEM_FLAG_RING | ApiConstants.ITEM_FLAG_RING | `int` | mapped |
| constant.ITEM_FLAG_AMULET | ApiConstants.ITEM_FLAG_AMULET | `int` | mapped |
| constant.ITEM_FLAG_BELT | ApiConstants.ITEM_FLAG_BELT | `int` | mapped |
| constant.ITEM_FLAG_DROPPED | ApiConstants.ITEM_FLAG_DROPPED | `int` | mapped |
| constant.ITEM_FLAG_MI | ApiConstants.ITEM_FLAG_MI | `int` | mapped |
| constant.ITEM_FLAG_MULTI | ApiConstants.ITEM_FLAG_MULTI | `int` | mapped |
| constant.ITEM_FLAG_NFOCUS | ApiConstants.ITEM_FLAG_NFOCUS | `int` | mapped |
| constant.ITEM_FLAG_CREATEAMMO | ApiConstants.ITEM_FLAG_CREATEAMMO | `int` | mapped |
| constant.ITEM_FLAG_NSPLIT | ApiConstants.ITEM_FLAG_NSPLIT | `int` | mapped |
| constant.ITEM_FLAG_DRINK | ApiConstants.ITEM_FLAG_DRINK | `int` | mapped |
| constant.ITEM_FLAG_TORCH | ApiConstants.ITEM_FLAG_TORCH | `int` | mapped |
| constant.ITEM_FLAG_THROW | ApiConstants.ITEM_FLAG_THROW | `int` | mapped |
| constant.ITEM_FLAG_ACTIVE | ApiConstants.ITEM_FLAG_ACTIVE | `int` | mapped |
| constant.ITEM_WEAR_NO | ApiConstants.ITEM_WEAR_NO | `int` | mapped |
| constant.ITEM_WEAR_TORSO | ApiConstants.ITEM_WEAR_TORSO | `int` | mapped |
| constant.ITEM_WEAR_HEAD | ApiConstants.ITEM_WEAR_HEAD | `int` | mapped |
| constant.ITEM_WEAR_LIGHT | ApiConstants.ITEM_WEAR_LIGHT | `int` | mapped |
| constant.UNRELIABLE | ApiConstants.UNRELIABLE | `int` | mapped |
| constant.UNRELIABLE_SEQUENCED | ApiConstants.UNRELIABLE_SEQUENCED | `int` | mapped |
| constant.RELIABLE | ApiConstants.RELIABLE | `int` | mapped |
| constant.RELIABLE_ORDERED | ApiConstants.RELIABLE_ORDERED | `int` | mapped |
| constant.RELIABLE_SEQUENCED | ApiConstants.RELIABLE_SEQUENCED | `int` | mapped |
| constant.WEAPON_1H | ApiConstants.WEAPON_1H | `int` | mapped |
| constant.WEAPON_2H | ApiConstants.WEAPON_2H | `int` | mapped |
| constant.WEAPON_BOW | ApiConstants.WEAPON_BOW | `int` | mapped |
| constant.WEAPON_CBOW | ApiConstants.WEAPON_CBOW | `int` | mapped |
| constant.TALENT_1H | ApiConstants.TALENT_1H | `int` | mapped |
| constant.TALENT_2H | ApiConstants.TALENT_2H | `int` | mapped |
| constant.TALENT_BOW | ApiConstants.TALENT_BOW | `int` | mapped |
| constant.TALENT_CROSSBOW | ApiConstants.TALENT_CROSSBOW | `int` | mapped |
| constant.TALENT_PICK_LOCKS | ApiConstants.TALENT_PICK_LOCKS | `int` | mapped |
| constant.TALENT_PICKPOCKET | ApiConstants.TALENT_PICKPOCKET | `int` | mapped |
| constant.TALENT_MAGE | ApiConstants.TALENT_MAGE | `int` | mapped |
| constant.TALENT_SNEAK | ApiConstants.TALENT_SNEAK | `int` | mapped |
| constant.TALENT_REGENERATE | ApiConstants.TALENT_REGENERATE | `int` | mapped |
| constant.TALENT_FIREMASTER | ApiConstants.TALENT_FIREMASTER | `int` | mapped |
| constant.TALENT_ACROBATIC | ApiConstants.TALENT_ACROBATIC | `int` | mapped |
| constant.TALENT_PICKPOCKET_UNUSED | ApiConstants.TALENT_PICKPOCKET_UNUSED | `int` | mapped |
| constant.TALENT_SMITH | ApiConstants.TALENT_SMITH | `int` | mapped |
| constant.TALENT_RUNES | ApiConstants.TALENT_RUNES | `int` | mapped |
| constant.TALENT_ALCHEMY | ApiConstants.TALENT_ALCHEMY | `int` | mapped |
| constant.TALENT_THROPHY | ApiConstants.TALENT_THROPHY | `int` | mapped |
| constant.TALENT_A | ApiConstants.TALENT_A | `int` | mapped |
| constant.TALENT_B | ApiConstants.TALENT_B | `int` | mapped |
| constant.TALENT_C | ApiConstants.TALENT_C | `int` | mapped |
| constant.TALENT_D | ApiConstants.TALENT_D | `int` | mapped |
| constant.TALENT_E | ApiConstants.TALENT_E | `int` | mapped |
| constant.TALENT_MAX | ApiConstants.TALENT_MAX | `int` | mapped |
| constant.WEAPONMODE_NONE | ApiConstants.WEAPONMODE_NONE | `int` | mapped |
| constant.WEAPONMODE_FIST | ApiConstants.WEAPONMODE_FIST | `int` | mapped |
| constant.WEAPONMODE_DAG | ApiConstants.WEAPONMODE_DAG | `int` | mapped |
| constant.WEAPONMODE_1HS | ApiConstants.WEAPONMODE_1HS | `int` | mapped |
| constant.WEAPONMODE_2HS | ApiConstants.WEAPONMODE_2HS | `int` | mapped |
| constant.WEAPONMODE_BOW | ApiConstants.WEAPONMODE_BOW | `int` | mapped |
| constant.WEAPONMODE_CBOW | ApiConstants.WEAPONMODE_CBOW | `int` | mapped |
| constant.WEAPONMODE_MAG | ApiConstants.WEAPONMODE_MAG | `int` | mapped |
| constant.WEAPONMODE_MAX | ApiConstants.WEAPONMODE_MAX | `int` | mapped |
| constant.WEATHER_SNOW | ApiConstants.WEATHER_SNOW | `int` | mapped |
| constant.WEATHER_RAIN | ApiConstants.WEATHER_RAIN | `int` | mapped |
| constant.PrecisionUnit.NANOSECONDS | ApiConstants.PrecisionUnitNanoseconds | `int` | mapped |
| constant.PrecisionUnit.MICROSECONDS | ApiConstants.PrecisionUnitMicroseconds | `int` | mapped |
| constant.PrecisionUnit.MILISECONDS | ApiConstants.PrecisionUnitMilliseconds | `int` | mapped |
