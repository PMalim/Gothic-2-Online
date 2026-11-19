using System.Collections;
using System.Globalization;
using System.Reflection;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>Rejestr metod [ScriptExport] dla <c>csharpCall</c>. Rejestracja: <c>server.Exports.Register(this)</c>.</summary>
public sealed class ScriptExportService
{
    private readonly Server server;
    private readonly Dictionary<string, (MethodInfo Method, object? Target)> exports = new(StringComparer.Ordinal);
    internal ScriptExportService(Server server) => this.server = server;

    public IReadOnlyCollection<string> Names => exports.Keys;

    public void Register(object handlers)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        server.CheckThread();
        var found = handlers.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(method => (method, attribute: method.GetCustomAttribute<ScriptExportAttribute>()))
            .Where(entry => entry.attribute is not null).ToArray();
        if (found.Length == 0) throw new ArgumentException($"{handlers.GetType().Name} has no [ScriptExport] methods.", nameof(handlers));
        foreach (var (method, attribute) in found)
        {
            string where = $"{method.DeclaringType?.Name}.{method.Name}";
            if (string.IsNullOrWhiteSpace(attribute!.Name)) throw new ArgumentException($"{where}: empty export name.");
            if (exports.ContainsKey(attribute.Name)) throw new ArgumentException($"Export '{attribute.Name}' is already registered.");
            if (typeof(Task).IsAssignableFrom(method.ReturnType))
                throw new ArgumentException($"{where}: csharpCall is synchronous; return a value and start async work with Server.Run.");
            foreach (var parameter in method.GetParameters())
                if (!Supports(parameter.ParameterType)) throw new ArgumentException($"{where}: unsupported parameter type {parameter.ParameterType.Name}.");
        }
        foreach (var (method, attribute) in found) exports.Add(attribute!.Name, (method, method.IsStatic ? null : handlers));
    }

    internal object? Invoke(object?[] arguments)
    {
        if (arguments.Length == 0 || arguments[0] is not string name) throw new ArgumentException("csharpCall(name, ...) expects the export name first.");
        if (!exports.TryGetValue(name, out var export))
            throw new KeyNotFoundException($"csharpCall: no [ScriptExport(\"{name}\")]. Available: {(exports.Count == 0 ? "none" : string.Join(", ", exports.Keys.Order()))}.");
        var parameters = export.Method.GetParameters();
        int given = arguments.Length - 1;
        if (given > parameters.Length) throw new ArgumentException($"csharpCall('{name}'): {given} arguments, at most {parameters.Length} expected.");
        var values = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            var parameter = parameters[i];
            if (i >= given)
            {
                if (!parameter.HasDefaultValue) throw new ArgumentException($"csharpCall('{name}'): missing argument '{parameter.Name}'.");
                values[i] = parameter.DefaultValue;
                continue;
            }
            try { values[i] = Convert(arguments[i + 1], parameter.ParameterType); }
            catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException or ArgumentException or KeyNotFoundException)
            { throw new ArgumentException($"csharpCall('{name}'): argument '{parameter.Name}': {error.Message}"); }
        }
        object? result;
        try { result = export.Method.Invoke(export.Target, values); }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            server.Log($"csharpCall('{name}') failed: {error.InnerException}");
            throw new InvalidOperationException($"csharpCall('{name}'): {error.InnerException.Message}");
        }
        return ToScript(result);
    }

    private static readonly Type[] Simple =
    [
        typeof(bool), typeof(int), typeof(long), typeof(float), typeof(double), typeof(string), typeof(Player), typeof(Npc), typeof(Character),
        typeof(PlayerId), typeof(NpcId), typeof(ItemInstance), typeof(NpcInstance), typeof(AnimationName), typeof(WorldName), typeof(Position),
    ];
    private static bool Supports(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return Simple.Contains(type) || type.IsEnum;
    }

    private object? Convert(object? raw, Type target)
    {
        Type type = Nullable.GetUnderlyingType(target) ?? target;
        if (raw is null)
        {
            if (!target.IsValueType || Nullable.GetUnderlyingType(target) is not null) return null;
            throw new ArgumentException("null is not allowed");
        }
        if (type == typeof(string)) return raw as string ?? throw new InvalidCastException("expected a string");
        if (type == typeof(bool)) return raw is bool flag ? flag : throw new InvalidCastException("expected a bool");
        if (type == typeof(int)) return checked((int)Integer(raw));
        if (type == typeof(long)) return Integer(raw);
        if (type == typeof(float)) return checked((float)Number(raw));
        if (type == typeof(double)) return Number(raw);
        if (type.IsEnum)
        {
            object value = raw is string text ? Enum.Parse(type, text, ignoreCase: true) : Enum.ToObject(type, Integer(raw));
            return Enum.IsDefined(type, value) ? value : throw new ArgumentException($"{raw} is not a {type.Name}");
        }
        if (type == typeof(Player)) return server.Players.Find(new PlayerId(checked((int)Integer(raw)))) ?? throw new KeyNotFoundException($"player {raw} is not connected");
        if (type == typeof(Npc)) return server.Npcs.Find(new NpcId(checked((int)Integer(raw)))) ?? throw new KeyNotFoundException($"NPC {raw} does not exist");
        if (type == typeof(Character))
        {
            int id = checked((int)Integer(raw));
            return id < server.MaxSlots ? server.Players.Find(new PlayerId(id)) ?? throw new KeyNotFoundException($"player {id} is not connected")
                : server.Npcs.Find(new NpcId(id)) ?? throw new KeyNotFoundException($"NPC {id} does not exist");
        }
        if (type == typeof(PlayerId)) return new PlayerId(checked((int)Integer(raw)));
        if (type == typeof(NpcId)) return new NpcId(checked((int)Integer(raw)));
        if (type == typeof(ItemInstance)) return new ItemInstance(Text(raw));
        if (type == typeof(NpcInstance)) return new NpcInstance(Text(raw));
        if (type == typeof(AnimationName)) return new AnimationName(Text(raw));
        if (type == typeof(WorldName)) return new WorldName(Text(raw));
        if (type == typeof(Position))
        {
            if (raw is not GameObject vector) throw new InvalidCastException("expected a table or Vec3 with x, y, z");
            return new Position(vector.Get<float>("x"), vector.Get<float>("y"), vector.Get<float>("z"));
        }
        throw new InvalidCastException($"unsupported type {type.Name}");
    }
    private static long Integer(object raw) => raw is long value ? value : throw new InvalidCastException("expected an integer");
    private static double Number(object raw) => raw switch { double value => value, long value => value, _ => throw new InvalidCastException("expected a number") };
    private static string Text(object raw) => raw as string ?? throw new InvalidCastException("expected a string");

    private static Dictionary<string, object?> Table(IDictionary dictionary)
    {
        var table = new Dictionary<string, object?>();
        var entries = dictionary.GetEnumerator(); // IDictionaryEnumerator: DictionaryEntry for every dictionary type
        while (entries.MoveNext()) table[entries.Key.ToString()!] = ToScript(entries.Value);
        return table;
    }
    private static object? ToScript(object? value) => value switch
    {
        null => null,
        bool or int or long or float or double or string => value,
        byte or sbyte or short or ushort or uint => System.Convert.ToInt64(value, CultureInfo.InvariantCulture),
        Enum enumValue => System.Convert.ToInt64(enumValue, CultureInfo.InvariantCulture),
        Character character => (long)character.NativeId,
        PlayerId id => (long)id.Value,
        NpcId id => (long)id.Value,
        VirtualWorldId id => (long)id.Value,
        ItemInstance or NpcInstance or AnimationName or WorldName => value.ToString(),
        Position position => new Dictionary<string, object?> { ["x"] = position.X, ["y"] = position.Y, ["z"] = position.Z },
        ColorRgb color => new Dictionary<string, object?> { ["r"] = (long)color.R, ["g"] = (long)color.G, ["b"] = (long)color.B },
        IDictionary dictionary => Table(dictionary),
        IEnumerable sequence => sequence.Cast<object?>().Select(ToScript).ToArray(),
        _ => throw new InvalidOperationException($"csharpCall cannot return {value.GetType().Name} to Squirrel."),
    };
}
