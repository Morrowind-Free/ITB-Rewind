using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Rewind.Lua;

/// <summary>Reading and writing the tiny Lua values the manifests are made of.</summary>
public static class LuaText
{
    internal static int SectionStart(string text, string name)
    {
        var section = Regex.Match(text, @"(?m)^[ \t]*" + Regex.Escape(name) + @"\s*=");
        return section.Success ? section.Index : -1;
    }

    public static string Quote(string? value)
    {
        value ??= "";
        return "\"" + value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n") + "\"";
    }

    public static string Unquote(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var decoded = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 == value.Length)
            {
                decoded.Append(value[i]);
                continue;
            }
            switch (value[++i])
            {
                case 'r': decoded.Append('\r'); break;
                case 'n': decoded.Append('\n'); break;
                case '"': case '\\': decoded.Append(value[i]); break;
                default: decoded.Append('\\').Append(value[i]); break;
            }
        }
        return decoded.ToString();
    }

    /// <summary>The value of <c>["name"] = 12</c>, wherever it appears in the first matching block.</summary>
    public static int? ReadInt(string? text, string name)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var match = Regex.Match(text!, "\\[\"" + Regex.Escape(name) + "\"\\]\\s*=\\s*(-?\\d+)");
        if (!match.Success) return null;
        return int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    public static string FormatInt(int? value) =>
        value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "nil";

    public static string ReadQuoted(string? text, string name)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var match = Regex.Match(text!, name + "\\s*=\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
        return match.Success ? Unquote(match.Groups[1].Value) : "";
    }
}
