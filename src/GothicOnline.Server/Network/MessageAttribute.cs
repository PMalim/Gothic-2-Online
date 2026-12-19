using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using GothicOnline.Api;

namespace GothicOnline.Network;

/// <summary>
/// Declares a server-to-client or client-to-server message. Public properties define its fields in declaration order:
/// bool, sbyte, byte, short, ushort, int, uint, float, string, enum, Position, ColorRgb, ItemInstance,
/// NpcInstance, AnimationName, WorldName and one-dimensional arrays or lists of those types.
/// Use a constructor with parameters matching the properties, or a parameterless constructor with writable properties.
/// Use <see cref="ProtocolScript"/> or ProtocolGen to generate the client script.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class MessageAttribute(ushort id) : Attribute
{
    public ushort Id { get; } = id;
}
