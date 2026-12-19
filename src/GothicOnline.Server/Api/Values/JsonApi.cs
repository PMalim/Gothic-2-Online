using System.Globalization;
using System.Text;

namespace GothicOnline.Api;

public sealed partial class JsonApi
{
    private string Dump(int binding, ScriptValue value, int indent, int indentChar, bool ensureAscii)
    {
        string json = Module.Invoke<string>(binding, null, [value, indent, indentChar, ensureAscii]);
        if (!ensureAscii || json.All(char.IsAscii)) return json;

        // G2O 0.4.1.3 leaves non-ASCII characters in the result even when ensureAscii is true.
        // Escape UTF-16 code units to preserve the original indentation and JSON structure.
        var result = new StringBuilder(json.Length);
        foreach (char character in json)
        {
            if (char.IsAscii(character)) result.Append(character);
            else result.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
        }
        return result.ToString();
    }
}
