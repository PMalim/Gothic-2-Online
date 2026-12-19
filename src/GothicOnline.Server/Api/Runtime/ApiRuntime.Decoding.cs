using GothicOnline.Scripting;

namespace GothicOnline.Api;

// Strictly decodes bridge values into C# types.
internal sealed partial class ApiRuntime
{
    private readonly Dictionary<Type, Dictionary<int, object>> enumByCode = [];

    internal T Decode<T>(object? raw, EventScope? scope = null)
    {
        // Fast paths for the hottest result types. typeof(T) checks are constants for the JIT, so each
        // instantiation keeps only its own branch; anything unusual falls through to the strict general path.
        if (typeof(T) == typeof(int) && raw is long integer && integer >= int.MinValue && integer <= int.MaxValue) return (T)(object)(int)integer;
        if (typeof(T) == typeof(int?))
        {
            if (raw is null) return default!;
            if (raw is long nullableInteger && nullableInteger >= int.MinValue && nullableInteger <= int.MaxValue) return (T)(object)(int?)(int)nullableInteger;
        }
        if (typeof(T) == typeof(bool) && raw is bool flag) return (T)(object)flag;
        if (typeof(T) == typeof(float) && raw is double number && double.IsFinite(number) && Math.Abs(number) <= float.MaxValue) return (T)(object)(float)number;
        if (typeof(T) == typeof(string) && raw is string text) return (T)(object)text;
        if (typeof(T) == typeof(WorldName?))
        {
            if (raw is null) return default!;
            if (raw is string world) return (T)(object)(WorldName?)new WorldName(world);
        }
        if (typeof(T) == typeof(VirtualWorldId?))
        {
            if (raw is null) return default!;
            if (raw is long virtualWorld && virtualWorld >= 0 && virtualWorld <= int.MaxValue) return (T)(object)(VirtualWorldId?)new VirtualWorldId((int)virtualWorld);
        }
        if (typeof(T) == typeof(Vec3Value?) || typeof(T) == typeof(Vec3Value))
        {
            if (raw is null && typeof(T) == typeof(Vec3Value?)) return default!;
            if (raw is object?[] { Length: 3 } fields && TryFloat(fields[0], out float x) && TryFloat(fields[1], out float y) && TryFloat(fields[2], out float z))
                return typeof(T) == typeof(Vec3Value) ? (T)(object)new Vec3Value(x, y, z) : (T)(object)(Vec3Value?)new Vec3Value(x, y, z);
        }
        return (T)Decode(typeof(T), raw, scope)!;
    }

    private static bool TryFloat(object? raw, out float value)
    {
        if (raw is double number && double.IsFinite(number) && Math.Abs(number) <= float.MaxValue)
        {
            value = (float)number;
            return true;
        }
        value = 0;
        return false;
    }

    private object? Decode(Type type, object? raw, EventScope? scope)
    {
        Type? nullable = Nullable.GetUnderlyingType(type);
        if (raw is null)
        {
            if (!type.IsValueType || nullable is not null) return null;
            if (type == typeof(ScriptValue)) return default(ScriptValue);
            throw new GothicApiContractException($"G2O returned null for {type.Name}.");
        }
        if (nullable is not null)
        {
            // G2O returns -1 for "no player/entity".
            if (raw is long id && id == -1 && (nullable == typeof(PlayerId) || nullable == typeof(EntityId))) return null;
            return Decode(nullable, raw, scope);
        }
        if (type == typeof(ScriptValue)) return Dynamic(raw, scope);
        if (type == typeof(uint) && raw is long unsigned && unsigned < 0) return unchecked((uint)checked((int)unsigned));
        if (type.IsArray) return DecodeArray(type, raw, scope);
        if (type.IsEnum) return DecodeEnum(type, raw);
        if (typeof(NativeObject).IsAssignableFrom(type)) return DecodeObject(type, raw, scope);
        return DecodeIdentifier(type, raw) ?? DecodeRecord(type, raw, scope) ?? DecodePrimitive(type, raw);
    }

    private Array DecodeArray(Type type, object raw, EventScope? scope)
    {
        if (raw is not object?[] input) throw Contract(raw, type);
        Type element = type.GetElementType()!;
        var array = Array.CreateInstance(element, input.Length);
        for (int i = 0; i < input.Length; i++) array.SetValue(Decode(element, input[i], scope), i);
        return array;
    }

    internal T DecodeEnum<T>(int code) where T : struct, Enum => (T)DecodeEnumCode(typeof(T), code);

    private object DecodeEnum(Type type, object raw) => DecodeEnumCode(type, BridgeValues.Convert<int>(raw));

    private object DecodeEnumCode(Type type, int code)
    {
        // Native code -> enum, built once per enum type from the server constants (O(1) per decode).
        if (!enumByCode.TryGetValue(type, out var codes))
        {
            codes = [];
            foreach (var name in ApiEnums.Names[type].Keys)
            {
                var value = (Enum)Enum.Parse(type, name);
                codes.TryAdd(EncodeEnum(value), value);
            }
            enumByCode.Add(type, codes);
        }
        if (codes.TryGetValue(code, out var known)) return known;
        if (type == typeof(DisconnectReason)) return DisconnectReason.Unknown;
        throw new GothicApiContractException($"Unknown {type.Name} native code {code}.");
    }

    private static object? DecodeIdentifier(Type type, object raw)
    {
        int Int() => BridgeValues.Convert<int>(raw);
        string Text() => BridgeValues.Convert<string>(raw);
        if (type == typeof(PlayerId)) return new PlayerId(Int());
        if (type == typeof(NpcId)) return new NpcId(Int());
        if (type == typeof(EntityId)) return new EntityId(Int());
        if (type == typeof(TimerId)) return new TimerId(Int());
        if (type == typeof(GroundItemId)) return new GroundItemId(Int());
        if (type == typeof(NpcActionId)) return new NpcActionId(Int());
        if (type == typeof(NpcActionType)) return new NpcActionType(Int());
        if (type == typeof(NpcActionStatus)) return new NpcActionStatus(Int());
        if (type == typeof(VirtualWorldId)) return new VirtualWorldId(Int());
        if (type == typeof(UnixTimestamp)) return new UnixTimestamp(BridgeValues.Convert<long>(raw));
        if (type == typeof(WorldName)) return new WorldName(Text());
        if (type == typeof(WaypointName)) return new WaypointName(Text());
        if (type == typeof(AnimationName)) return new AnimationName(Text());
        if (type == typeof(MdsName)) return new MdsName(Text());
        if (type == typeof(ItemInstance)) return new ItemInstance(Text());
        if (type == typeof(NpcInstance)) return new NpcInstance(Text());
        return null;
    }

    private static object DecodePrimitive(Type type, object raw)
    {
        if (type == typeof(int)) return BridgeValues.Convert<int>(raw);
        if (type == typeof(float)) return BridgeValues.Convert<float>(raw);
        if (type == typeof(double)) return BridgeValues.Convert<double>(raw);
        if (type == typeof(long)) return BridgeValues.Convert<long>(raw);
        if (type == typeof(bool)) return BridgeValues.Convert<bool>(raw);
        if (type == typeof(string)) return BridgeValues.Convert<string>(raw);
        if (type == typeof(byte)) return BridgeValues.Convert<byte>(raw);
        if (type == typeof(sbyte)) return BridgeValues.Convert<sbyte>(raw);
        if (type == typeof(short)) return BridgeValues.Convert<short>(raw);
        if (type == typeof(ushort)) return BridgeValues.Convert<ushort>(raw);
        if (type == typeof(uint)) return BridgeValues.Convert<uint>(raw);
        throw Contract(raw, type);
    }

    private static GothicApiContractException Contract(object? value, Type expected) =>
        new($"G2O returned {value?.GetType().Name ?? "null"}; expected {expected.Name}.");

    internal static void Release(object? raw) => BridgeValues.Release(raw);
}
