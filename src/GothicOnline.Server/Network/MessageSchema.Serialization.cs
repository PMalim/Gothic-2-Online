using System.Collections;
using GothicOnline.Api;

namespace GothicOnline.Network;

internal sealed partial class MessageSchema
{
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
