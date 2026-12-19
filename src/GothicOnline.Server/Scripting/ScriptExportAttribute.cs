using System.Collections;
using System.Globalization;
using System.Reflection;
using GothicOnline.Scripting;

namespace GothicOnline;

/// <summary>
/// Exposes a C# method to Squirrel through <c>csharpCall("name", arguments...)</c>.
/// Use exports when a Squirrel script needs to invoke game-mode logic.
/// Parameters include booleans, numbers, strings, enums (name or number), players, NPCs and characters (IDs),
/// typed IDs and names, and positions as a table or Vec3.
/// Results may be void, scalars, entity IDs, position and color tables, typed identifiers, arrays, lists
/// or dictionaries with string keys. Exceptions become Squirrel errors.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ScriptExportAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
