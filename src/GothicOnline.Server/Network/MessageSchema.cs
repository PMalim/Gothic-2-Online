using System.Reflection;

namespace GothicOnline.Network;

/// <summary>Message schema shared by the server and the client script generator.</summary>
internal sealed partial class MessageSchema
{
    // Weak: keys are gamemode types; a strong static cache in the shared SDK would pin every hot-reloaded version.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Type, MessageSchema> cache = new();
    internal required Type Type { get; init; }
    internal required ushort Id { get; init; }
    internal required MessageField[] Fields { get; init; }
    internal ConstructorInfo? Constructor { get; init; }

    internal static IEnumerable<Type> MessageTypes(Assembly assembly) =>
        assembly.GetTypes().Where(type => type.GetCustomAttribute<MessageAttribute>() is not null).OrderBy(type => type.GetCustomAttribute<MessageAttribute>()!.Id);

    internal static MessageSchema For(Type type)
    {
        lock (cache)
        {
            if (cache.TryGetValue(type, out var known)) return known;
            var attribute = type.GetCustomAttribute<MessageAttribute>()
                ?? throw new ArgumentException($"{type.Name} needs [Message(id)].");
            var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.GetIndexParameters().Length == 0 && p.CanRead && p.Name != "EqualityContract")
                .OrderBy(p => p.MetadataToken).ToArray();
            var fields = properties.Select(p => Field(type, p)).ToArray();
            var constructor = type.GetConstructors().FirstOrDefault(c =>
            {
                var ps = c.GetParameters();
                return ps.Length == properties.Length && ps.Zip(properties).All(x =>
                    string.Equals(x.First.Name, x.Second.Name, StringComparison.OrdinalIgnoreCase) && x.First.ParameterType == x.Second.PropertyType);
            });
            if (constructor is null && (type.GetConstructor(Type.EmptyTypes) is null && !type.IsValueType || properties.Any(p => !p.CanWrite)))
                throw new ArgumentException($"{type.Name}: needs a constructor matching all properties (e.g. a positional record) or a parameterless constructor with setters.");
            var names = fields.Select(f => f.ScriptName).ToArray();
            if (names.Distinct(StringComparer.Ordinal).Count() != names.Length) throw new ArgumentException($"{type.Name}: field names collide in Squirrel.");
            var schema = new MessageSchema { Type = type, Id = attribute.Id, Fields = fields, Constructor = constructor };
            cache.AddOrUpdate(type, schema);
            return schema;
        }
    }

    private static MessageField Field(Type owner, PropertyInfo property)
    {
        Type type = property.PropertyType;
        Type? element = type.IsArray ? type.GetElementType()
            : type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : null;
        Type scalar = element ?? type;
        FieldKind kind = KindOf(scalar) ?? throw new ArgumentException($"{owner.Name}.{property.Name}: unsupported type {type.Name}.");
        string name = char.ToLowerInvariant(property.Name[0]) + property.Name[1..];
        return new MessageField(property, name, kind, type, element is not null, element);
    }

    private static FieldKind? KindOf(Type type)
    {
        if (type == typeof(bool)) return FieldKind.Bool;
        if (type == typeof(sbyte)) return FieldKind.Int8;
        if (type == typeof(byte)) return FieldKind.UInt8;
        if (type == typeof(short)) return FieldKind.Int16;
        if (type == typeof(ushort)) return FieldKind.UInt16;
        if (type == typeof(int)) return FieldKind.Int32;
        if (type == typeof(uint)) return FieldKind.UInt32;
        if (type == typeof(float)) return FieldKind.Float;
        if (type == typeof(string)) return FieldKind.String;
        if (type.IsEnum && Enum.GetUnderlyingType(type) == typeof(int)) return FieldKind.Enum;
        if (type == typeof(Position)) return FieldKind.Position;
        if (type == typeof(ColorRgb)) return FieldKind.Color;
        if (type == typeof(ItemInstance) || type == typeof(NpcInstance) || type == typeof(AnimationName) || type == typeof(WorldName)) return FieldKind.Text;
        return null;
    }
}
