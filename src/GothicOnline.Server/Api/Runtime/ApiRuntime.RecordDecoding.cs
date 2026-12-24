using GothicOnline.Scripting;

namespace GothicOnline.Api;

internal sealed partial class ApiRuntime
{
    /// <summary>
    /// Bindings with a native projection deliver records as a positional array (field order from
    /// tools/Scripts/generate-api.mjs). Event payloads still deliver tables, read here by field name.
    /// </summary>
    private object? DecodeRecord(Type type, object raw, EventScope? scope)
    {
        object?[]? positional = raw as object?[];
        int next = 0;
        T Field<T>(string name)
        {
            if (positional is null) return FieldValue<T>(raw, name, scope);
            if (next >= positional.Length) throw new GothicApiContractException($"Native record for {type.Name} is missing field '{name}'.");
            return Decode<T>(positional[next++], scope);
        }
        if (type == typeof(Vec3Value)) return new Vec3Value(Field<float>("x"), Field<float>("y"), Field<float>("z"));
        if (type == typeof(Vec2iValue)) return new Vec2iValue(Field<int>("x"), Field<int>("y"));
        if (type == typeof(ColorValue)) return new ColorValue(Field<int>("r"), Field<int>("g"), Field<int>("b"), Field<int>("a"));
        if (type == typeof(WorldTime)) return new WorldTime(Field<int>("day"), Field<int>("hour"), Field<int>("min"));
        if (type == typeof(ClockTime)) return new ClockTime(Field<int>("hour"), Field<int>("min"));
        if (type == typeof(DaedalusSymbol)) return new DaedalusSymbol(Field<string>("name"), Field<int>("index"));
        if (type == typeof(Scale3)) return new Scale3(Field<float>("x"), Field<float>("y"), Field<float>("z"));
        if (type == typeof(WaypointInfo)) return new WaypointInfo(Field<WaypointName>("name"), new Position(Field<float>("x"), Field<float>("y"), Field<float>("z")));
        if (type == typeof(PlayerVisual))
            return new PlayerVisual(Field<string>("bodyModel"), Field<int>("bodyTxt"), Field<string>("headModel"), Field<int>("headTxt"), Field<int>("teethTxt"), Field<int>("skinColor"));
        if (type == typeof(FaceAnimation)) return new FaceAnimation(Field<AnimationName>("aniName"), Field<int>("layer"));
        if (type == typeof(NpcActionInfo)) return new NpcActionInfo(Field<NpcActionType>("type"), Field<NpcActionId>("id"), Field<NpcActionStatus>("status"));
        if (type == typeof(NpcActionEntry)) return new NpcActionEntry(Field<NpcActionType>("type"), Field<NpcActionId>("id"));
        if (type == typeof(BanInfo)) return DecodeBan(raw, scope);
        return null;
    }

    private BanInfo DecodeBan(object raw, EventScope? scope)
    {
        var fields = ReadFields(raw);
        try
        {
            T? Optional<T>(string key) => fields.TryGetValue(key, out var value) ? Decode<T>(value, scope) : default;
            return new BanInfo(Optional<string>("serial"), Optional<string>("mac"), Optional<string>("ip"), Optional<string>("name"),
                Optional<string>("reason"), Optional<UnixTimestamp?>("timestamp"), Optional<ScriptTable>("meta"));
        }
        finally
        {
            foreach (var value in fields.Values) Release(value);
        }
    }

    private T FieldValue<T>(object raw, string name, EventScope? scope)
    {
        if (raw is not GameObject game) throw Contract(raw, typeof(ScriptTable));
        object? field = server.Invoke(Operation.Get, game.GetHandle(server), null, [name]);
        try { return Decode<T>(field, scope); }
        finally { Release(field); }
    }

    private Dictionary<string, object?> ReadFields(object raw)
    {
        if (raw is not GameObject game) throw Contract(raw, typeof(ScriptTable));
        var entries = (object?[])server.Invoke(Operation.Entries, game.GetHandle(server), null, [])!;
        var fields = new Dictionary<string, object?>();
        for (int i = 0; i < entries.Length; i += 2) fields.Add((string)entries[i]!, entries[i + 1]);
        return fields;
    }
}
