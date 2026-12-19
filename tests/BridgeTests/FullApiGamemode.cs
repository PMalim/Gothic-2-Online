using GothicOnline;
using GothicOnline.Api;
using System.Reflection;

namespace BridgeTests;

public sealed class FullApiGamemode : IGamemode
{
    private Server server = null!;
    private Packet? expiredPacket;
    private PlayerDamageEvent? expiredDamage;
    private int packets;
    public void Start(Server server)
    {
        this.server=server;
        var api=server.Api;
        // No dynamic entry points on the public documentation modules or concrete native classes.
        foreach(var type in typeof(GothicApi).Assembly.GetExportedTypes().Where(t=>t.Namespace=="GothicOnline.Api"))
        foreach(var method in type.GetMethods(BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly))
        {
            if(method.Name is "Equals" or "GetHashCode" or "ToString")continue;
            Check(method.ReturnType!=typeof(object),$"Untyped return: {type.Name}.{method.Name}");
            Check(!method.GetParameters().Any(p=>p.ParameterType==typeof(object)||p.ParameterType==typeof(object[])), $"Untyped argument: {type.Name}.{method.Name}");
            Check(!method.IsGenericMethod||method.Name=="CreateFunction",$"Generic API escape hatch: {type.Name}.{method.Name}");
        }
        using(var a=new Vec3(server,1,2,3))
        using(var b=new Vec3(server,4,5,6))
        using(var cross=Vec3.Cross(a,b))
        {
            Equal(-3f,cross.X);Equal(6f,cross.Y);Equal(-3f,cross.Z);
            a.X=2;Equal(2f,a.X);Check(ReferenceEquals(a,a.Normalize()),"Reference result must preserve receiver identity.");
            using var mat=new Mat4(server);mat.SetScaling(b);
        }
        using(var packet=new Packet(server))
        {
            packet.WriteInt8(-128);packet.WriteUInt8(255);packet.WriteInt16(-32768);packet.WriteUInt16(65535);
            packet.WriteInt32(int.MinValue);packet.WriteUInt32(uint.MaxValue);packet.WriteFloat(1.25f);packet.WriteBool(true);packet.WriteString("CP1250 \u010C\u0158\u017D");
            using var blob=api.CreateBlob([0,128,255]);packet.WriteBlob(blob);
            Equal((sbyte)-128,packet.ReadInt8());Equal((byte)255,packet.ReadUInt8());Equal((short)-32768,packet.ReadInt16());Equal((ushort)65535,packet.ReadUInt16());
            Equal(int.MinValue,packet.ReadInt32());Equal(uint.MaxValue,packet.ReadUInt32());Equal(1.25f,packet.ReadFloat());Equal(true,packet.ReadBool());Equal("CP1250 \u010C\u0158\u017D",packet.ReadString());
            using var restored=packet.ReadBlob();Check(restored.ToArray().SequenceEqual(new byte[]{0,128,255}),"Blob changed in transit.");
            packet.Send(new PlayerId(0),PacketReliability.ReliableOrdered);
        }
        Equal(new WorldTime(2,10,15),api.Server.GetTime());
        Equal(new Scale3(1,2,3),api.Server.GetPlayerScale(new EntityId(0))!.Value);
        Check(api.Server.GetNpcHostPlayer(new NpcId(16)) is null,"Host -1 should map to null.");
        Check(api.Server.GetPlayerHealth(new EntityId(1)) is null,"Nullable result lost null.");
        Equal(new NpcActionInfo(new NpcActionType(22),new NpcActionId(8),new NpcActionStatus(1)),api.Server.GetNpcAction(new NpcId(16),0)!.Value);
        using(var symbol=api.Daedalus.Instance("PC_HERO"))
        {
            using var name=symbol["name"];Equal("Hero",name.Text);
            foreach(var pair in symbol){pair.Key.Dispose();pair.Value.Dispose();}
        }
        using(var table=api.CreateTable([new((ScriptValue)"key",(ScriptValue)42)]))Equal(42L,table["key"].Integer);
        using(var callback=api.CreateFunction<int,string>((number,text)=>{Equal(7,number);Equal("timer",text);server.Scripting.Call("mark","timer");}))
        {
            api.Shared.SetTimer(callback,50,1,7,"timer");
        }
        using(var callback=api.CreateFunction<int>(number=>server.Scripting.Call("mark","custom"+number)))
        {
            api.Shared.AddEventHandler("custom",callback);
            api.Shared.CallEvent("custom",9);
        }
        using(var callback=api.CreateFunction((Func<ScriptValue[],ScriptValue>)(values=>values[0].Integer+1)))
        using(var result=callback.Invoke(41))Equal(42L,result.Integer);
        api.Server.PushNpcAction(new NpcId(16),new TestAction(server));
        api.Events.OnPacket(e=>{Equal(new PlayerId(0),e.Playerid);expiredPacket=e.Packet;Equal(123,e.Packet.ReadInt32());packets++;});
        api.Events.OnPlayerDamage(e=>{Check(e.Killerid is null,"Killer -1 should map to null.");expiredDamage=e;e.Description.Damage=17;e.Cancel();server.Scripting.Call("mark","damage");});
        server.Scripting.Subscribe("verifyFullApi",eventArgs=>
        {
            Equal(1,packets);Throws<ObjectDisposedException>(()=>expiredPacket!.ReadInt32());
            Throws<InvalidOperationException>(()=>expiredDamage!.Cancel());
            Throws<ObjectDisposedException>(()=>_ = expiredDamage!.Description.Damage);
            server.Scripting.Call("mark","verified");
        });
        server.Scripting.Call("mark","full-start");
    }
    private sealed class TestAction:NpcAction
    {
        private readonly Server server;
        public TestAction(Server server):base(server)=>this.server=server;
        public override void OnFinished(NpcId npcId,bool result){Equal(new NpcId(16),npcId);Equal(true,result);server.Scripting.Call("mark","finished");}
        public override void OnSerialize(Packet packet){packet.WriteInt32(77);server.Scripting.Call("mark","serialized");}
    }
    public void Stop() { }
    private static void Check(bool value,string message){if(!value)throw new Exception(message);}
    private static void Equal<T>(T expected,T actual){if(!EqualityComparer<T>.Default.Equals(expected,actual))throw new Exception($"Expected {expected}; got {actual}.");}
    private static void Throws<T>(Action action) where T:Exception {try{action();}catch(T){return;}throw new Exception($"Expected {typeof(T).Name}.");}
}
