using System.Globalization;
using System.Reflection;
using System.Text;

namespace GothicOnline.Commands;

/// <summary>
/// Metoda komendy czatu. Pierwszy parametr to <see cref="Player"/> wywołujący; kolejne są parsowane z tekstu:
/// string, int, long, float, double, bool, enum, Player (id lub nick), ItemInstance, NpcInstance, AnimationName,
/// WorldName, TimeSpan (np. 30s, 5m, 2h, 1d). Parametry z wartością domyślną lub typu nullable są opcjonalne.
/// Ostatni parametr string z <see cref="RestAttribute"/> przyjmuje resztę linii. Metoda może zwrócić
/// void, string (wiadomość dla gracza) albo Task (praca asynchroniczna przez Server.Run).
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class CommandAttribute(string name) : Attribute
{
    public string Name { get; } = name;
    public string? Description { get; init; }
    public string[] Aliases { get; init; } = [];
    /// <summary>Wymagane uprawnienie, sprawdzane przez <see cref="CommandService.Permissions"/>.</summary>
    public string? Permission { get; init; }
}

/// <summary>Ostatni parametr string otrzymuje całą resztę linii komendy (np. treść wiadomości).</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class RestAttribute : Attribute;
