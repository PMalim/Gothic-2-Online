using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using GothicOnline.Api;

namespace GothicOnline.Network;

/// <summary>
/// Wiadomość protokołu serwer ↔ klient. Pola to publiczne właściwości w kolejności deklaracji:
/// bool, sbyte, byte, short, ushort, int, uint, float, string, enum, Position, ColorRgb, ItemInstance,
/// NpcInstance, AnimationName, WorldName oraz tablice/listy tych typów (bez zagnieżdżania).
/// Typ musi mieć konstruktor z parametrami nazwanymi jak właściwości (np. record) albo pusty konstruktor i settery.
/// Kod klienta generuje <see cref="ProtocolScript"/> (np. narzędzie tools/ProtocolGen).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class MessageAttribute(ushort id) : Attribute
{
    public ushort Id { get; } = id;
}
