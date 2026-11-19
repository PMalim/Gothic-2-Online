using System.Collections;
using System.Globalization;
using System.Reflection;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>
/// Metoda C# wywoływana ze skryptów Squirrel: <c>csharpCall("nazwa", argumenty...)</c>. Pozwala stopniowo
/// przenosić logikę z .nut do C# (np. acp.nut woła sprawdzenie uprawnień z C#).
/// Parametry: bool, int, long, float, double, string, enum (nazwa lub liczba), Player, Npc, Character (id),
/// PlayerId, NpcId, ItemInstance, NpcInstance, AnimationName, WorldName, Position (tabela/Vec3 z x, y, z).
/// Wynik: void, bool, liczby, string, enum (liczba), Player/Npc/Character (id), Position/ColorRgb (tabela),
/// identyfikatory, tablice/listy i słowniki string → wartość. Wyjątek staje się błędem Squirrel.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ScriptExportAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
