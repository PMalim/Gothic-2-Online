using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using GothicOnline.Api;

namespace GothicOnline.Network;

internal enum FieldKind { Bool, Int8, UInt8, Int16, UInt16, Int32, UInt32, Float, String, Enum, Position, Color, Text }

internal sealed record MessageField(PropertyInfo Property, string ScriptName, FieldKind Kind, Type ValueType, bool IsArray, Type? ElementType)
{
    internal Type Scalar => ElementType ?? ValueType;
}

/// <summary>Schemat wiadomości wyliczony z typu C#; wspólne źródło dla serwera i generatora klienta.</summary>
internal sealed class MessageSchema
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

    internal void Write(Packet packet, object message)
    {
        foreach (var field in Fields)
        {
            object? value = field.Property.GetValue(message);
            if (!field.IsArray) { WriteScalar(packet, field, value); continue; }
            var items = (value as IList) ?? Array.Empty<object>();
            if (items.Count > ushort.MaxValue) throw new ArgumentException($"{Type.Name}.{field.Property.Name}: more than {ushort.MaxValue} items.");
            packet.WriteUInt16((ushort)items.Count);
            foreach (object? item in items) WriteScalar(packet, field, item);
        }
    }

    private void WriteScalar(Packet packet, MessageField field, object? value)
    {
        switch (field.Kind)
        {
            case FieldKind.Bool: packet.WriteBool((bool)value!); break;
            case FieldKind.Int8: packet.WriteInt8((sbyte)value!); break;
            case FieldKind.UInt8: packet.WriteUInt8((byte)value!); break;
            case FieldKind.Int16: packet.WriteInt16((short)value!); break;
            case FieldKind.UInt16: packet.WriteUInt16((ushort)value!); break;
            case FieldKind.Int32: packet.WriteInt32((int)value!); break;
            case FieldKind.UInt32: packet.WriteUInt32((uint)value!); break;
            case FieldKind.Float:
                float number = (float)value!;
                if (!float.IsFinite(number)) throw new ArgumentException($"{Type.Name}.{field.Property.Name}: non-finite float.");
                packet.WriteFloat(number); break;
            case FieldKind.String: packet.WriteString((string?)value ?? ""); break;
            case FieldKind.Enum: packet.WriteInt32((int)value!); break;
            case FieldKind.Position:
                var position = (Position)value!;
                packet.WriteFloat(position.X); packet.WriteFloat(position.Y); packet.WriteFloat(position.Z); break;
            case FieldKind.Color:
                var color = (ColorRgb)value!;
                packet.WriteUInt8(color.R); packet.WriteUInt8(color.G); packet.WriteUInt8(color.B); break;
            case FieldKind.Text: packet.WriteString(value?.ToString() ?? throw new ArgumentException($"{Type.Name}.{field.Property.Name} is not set.")); break;
        }
    }

    internal object Read(Packet packet)
    {
        var values = new object?[Fields.Length];
        for (int i = 0; i < Fields.Length; i++)
        {
            var field = Fields[i];
            if (!field.IsArray) { values[i] = ReadScalar(packet, field); continue; }
            int count = packet.ReadUInt16();
            var array = Array.CreateInstance(field.Scalar, count);
            for (int j = 0; j < count; j++) array.SetValue(ReadScalar(packet, field), j);
            values[i] = field.ValueType.IsArray ? array : Activator.CreateInstance(field.ValueType, array);
        }
        if (Constructor is not null) return Constructor.Invoke(values);
        object instance = Activator.CreateInstance(Type)!;
        for (int i = 0; i < Fields.Length; i++) Fields[i].Property.SetValue(instance, values[i]);
        return instance;
    }

    private static object ReadScalar(Packet packet, MessageField field) => field.Kind switch
    {
        FieldKind.Bool => packet.ReadBool(),
        FieldKind.Int8 => packet.ReadInt8(),
        FieldKind.UInt8 => packet.ReadUInt8(),
        FieldKind.Int16 => packet.ReadInt16(),
        FieldKind.UInt16 => packet.ReadUInt16(),
        FieldKind.Int32 => packet.ReadInt32(),
        FieldKind.UInt32 => packet.ReadUInt32(),
        FieldKind.Float => packet.ReadFloat(),
        FieldKind.String => packet.ReadString(),
        FieldKind.Enum => ReadEnum(packet, field.Scalar),
        FieldKind.Position => new Position(packet.ReadFloat(), packet.ReadFloat(), packet.ReadFloat()),
        FieldKind.Color => new ColorRgb(packet.ReadUInt8(), packet.ReadUInt8(), packet.ReadUInt8()),
        FieldKind.Text => Activator.CreateInstance(field.Scalar, packet.ReadString())!,
        _ => throw new InvalidOperationException(),
    };
    private static object ReadEnum(Packet packet, Type type)
    {
        int value = packet.ReadInt32();
        object result = Enum.ToObject(type, value);
        if (!Enum.IsDefined(type, result)) throw new ArgumentException($"Unknown {type.Name} value {value}.");
        return result;
    }
}
