using System.Collections;
using GothicOnline.Scripting;

namespace GothicOnline.Api;

// Encodes managed values for the bridge, including numbers, strings, arrays, tables and handles.
internal sealed partial class ApiRuntime
{
    private readonly Dictionary<(Type Type, string Name), int> enumValues = [];

    /// <summary>Holds temporary Squirrel objects created for one call.</summary>
    private sealed class TemporaryObjects : IDisposable
    {
        private List<IDisposable>? values;
        internal void Add(IDisposable value) => (values ??= []).Add(value);
        public void Dispose()
        {
            if (values is null) return;
            foreach (var item in values) item.Dispose();
        }
    }

    /// <summary>Per-type facts computed once instead of with reflection on every call.</summary>
    private static class TypeTraits<T>
    {
        internal static readonly bool IsWrappableObject =
            typeof(NativeObject).IsAssignableFrom(Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T)) && typeof(T) != typeof(NpcActionDefinition);
    }

    private object? Encode(object? value, TemporaryObjects temporary)
    {
        switch (value)
        {
            case null: return null;
            // Most common argument kinds first; they need no conversion.
            case int or long or bool or string or double: return value;
            case float v: return (double)v;
            case ScriptValue v: return Encode(v.Value, temporary);
            case NativeObject v: v.Ensure(server); return v.Handle;
            case PlayerId v: return v.Value;
            case NpcId v: return v.Value;
            case EntityId v: return v.Value;
            case TimerId v: return v.Value;
            case GroundItemId v: return v.Value;
            case NpcActionId v: return v.Value;
            case NpcActionType v: return v.Value;
            case NpcActionStatus v: return v.Value;
            case UnixTimestamp v: return v.Seconds;
            case VirtualWorldId v: return v.Value;
            case WorldName v: return v.Value;
            case WaypointName v: return v.Value;
            case AnimationName v: return v.Value;
            case MdsName v: return v.Value;
            case ItemInstance v: return v.Value;
            case NpcInstance v: return v.Value;
            case Enum v: return EncodeEnum(v);
            case uint v when IntPtr.Size == 4: return unchecked((int)v);
            case BanInfo v: return EncodeBan(v, temporary);
            case GroundItemOptions v: return EncodeGroundItem(v);
            case NpcAction action:
                if (!ReferenceEquals(action.Owner, server)) throw new ArgumentException("NPC action belongs to a different server.");
                var native = MaterializeAction(action);
                temporary.Add(native);
                return native;
            case IDictionary table:
                var converted = new Hashtable();
                foreach (DictionaryEntry entry in table) converted[Encode(entry.Key, temporary)!] = Encode(entry.Value, temporary);
                return converted;
            case IEnumerable sequence when value is not string:
                return sequence.Cast<object?>().Select(item => Encode(item, temporary)).ToArray();
            default: return value;
        }
    }

    private Dictionary<string, object?> EncodeBan(BanInfo ban, TemporaryObjects temporary)
    {
        var table = new Dictionary<string, object?>();
        if (ban.Serial is not null) table["serial"] = ban.Serial;
        if (ban.Mac is not null) table["mac"] = ban.Mac;
        if (ban.Ip is not null) table["ip"] = ban.Ip;
        if (ban.Name is not null) table["name"] = ban.Name;
        if (ban.Reason is not null) table["reason"] = ban.Reason;
        if (ban.Timestamp is not null) table["timestamp"] = ban.Timestamp.Value.Seconds;
        if (ban.Meta is not null) table["meta"] = Encode(ban.Meta, temporary);
        return table;
    }

    private static Dictionary<string, object?> EncodeGroundItem(GroundItemOptions options)
    {
        var table = new Dictionary<string, object?>
        {
            ["instance"] = options.Instance.Value,
            ["amount"] = options.Amount,
            ["physicsEnabled"] = options.PhysicsEnabled,
            ["position"] = new Dictionary<string, object?> { ["x"] = options.Position.X, ["y"] = options.Position.Y, ["z"] = options.Position.Z },
            ["rotation"] = new Dictionary<string, object?> { ["x"] = options.Rotation.X, ["y"] = options.Rotation.Y, ["z"] = options.Rotation.Z },
            ["virtualWorld"] = options.VirtualWorld.Value,
        };
        if (options.World.HasValue) table["world"] = options.World.Value.Value;
        return table;
    }

    /// <summary>Maps a C# enum value to a cached constant from G2O.</summary>
    private int EncodeEnum(Enum value)
    {
        Type type = value.GetType();
        string name = value.ToString();
        if (enumValues.TryGetValue((type, name), out int result)) return result;
        if (!ApiEnums.Names.TryGetValue(type, out var names) || !names.TryGetValue(name, out string? native))
            throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown API enum value.");
        result = server.Constant<int>(native);
        enumValues.Add((type, name), result);
        return result;
    }
}
