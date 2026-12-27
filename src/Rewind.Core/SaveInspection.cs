using System.Text;
using Rewind.Lua;

namespace Rewind;

/// <summary>How complete a Lua game save looks without running it.</summary>
public enum SaveHealth
{
    Normal,
    Unverified,
    Damaged,
}

/// <summary>Checks GameData / RegionData saves for structural completeness.</summary>
public static class SaveInspection
{
    const int MaxDepth = 64;

    /// <summary>Inspects save text. The input string is never modified.</summary>
    public static SaveHealth Inspect(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Contains('\0')) return SaveHealth.Damaged;
        var prepared = new StringBuilder(text.Length);
        if (!TryScan(text, prepared, out var scan) || scan.Damaged || scan.ContentLength == 0)
            return SaveHealth.Damaged;
        if (!scan.HasGameData || !scan.HasRegionData) return SaveHealth.Unverified;
        try
        {
            var canon = LuaCanon.Canonical(prepared.ToString());
            return HasTopLevel(canon, "GameData") && HasTopLevel(canon, "RegionData")
                ? SaveHealth.Normal : SaveHealth.Unverified;
        }
        catch (FormatException) { return SaveHealth.Unverified; }
    }

    static bool HasTopLevel(string canon, string name)
    {
        var prefix = name + "={";
        var start = 0;
        while (start <= canon.Length)
        {
            var end = canon.IndexOf('\n', start);
            if (end < 0) end = canon.Length;
            var line = canon.AsSpan(start, end - start);
            if (line.StartsWith(prefix, StringComparison.Ordinal)
                && line.EndsWith("}", StringComparison.Ordinal))
                return true;
            if (end == canon.Length) break;
            start = end + 1;
        }
        return false;
    }

    static bool TryScan(string text, StringBuilder? rewrite, out ScanInfo info)
    {
        info = new ScanInfo();
        var i = 0;
        if (text.Length > 0 && text[0] == '\uFEFF')
        {
            rewrite?.Append(text[0]);
            i = 1;
        }

        var stack = new char[MaxDepth + 1];
        var depth = 0;
        var expectValue = false;
        var lastSignificant = '\0';
        var content = 0;

        while (i < text.Length)
        {
            var c = text[i];

            if (c is ' ' or '\t' or '\r' or '\n')
            {
                rewrite?.Append(c);
                i++;
                continue;
            }

            if (c == '-' && i + 1 < text.Length && text[i + 1] == '-')
            {
                if (!SkipComment(text, ref i, rewrite, ref info))
                    return false;
                continue;
            }

            content++;

            if (c == '"' || c == '\'')
            {
                if (!ReadShortString(text, ref i, rewrite, c, ref info))
                    return false;
                expectValue = false;
                lastSignificant = c;
                continue;
            }

            if (c == '[' && TryLongBracketOpen(text, i, out var eq, out var openLen))
            {
                if (!ReadLongBracket(text, ref i, rewrite, eq, openLen, asString: true, ref info))
                    return false;
                expectValue = false;
                lastSignificant = ']';
                continue;
            }

            if (c is '{' or '[' or '(')
            {
                if (depth >= MaxDepth)
                {
                    info.Damaged = true;
                    return false;
                }
                stack[depth++] = c;
                rewrite?.Append(c);
                i++;
                expectValue = c == '{';
                lastSignificant = c;
                continue;
            }

            if (c is '}' or ']' or ')')
            {
                if (depth == 0 || !Closes(stack[depth - 1], c))
                {
                    info.Damaged = true;
                    return false;
                }
                if (expectValue && lastSignificant == '=')
                {
                    info.Damaged = true;
                    return false;
                }
                depth--;
                rewrite?.Append(c);
                i++;
                expectValue = false;
                lastSignificant = c;
                continue;
            }

            if (c == '=')
            {
                if (i + 1 < text.Length && text[i + 1] == '=')
                {
                    rewrite?.Append("==");
                    i += 2;
                    expectValue = false;
                    lastSignificant = '=';
                    continue;
                }
                rewrite?.Append(c);
                i++;
                expectValue = true;
                lastSignificant = '=';
                continue;
            }

            if (c == ',')
            {
                if (expectValue && lastSignificant == '=')
                {
                    info.Damaged = true;
                    return false;
                }
                rewrite?.Append(c);
                i++;
                expectValue = false;
                lastSignificant = c;
                continue;
            }

            if (IsIdentStart(c))
            {
                var start = i;
                i++;
                while (i < text.Length && IsIdentPart(text[i])) i++;
                var ident = text.Substring(start, i - start);
                rewrite?.Append(ident);

                var look = i;
                while (look < text.Length && text[look] is ' ' or '\t' or '\r' or '\n') look++;
                if (depth == 0 && look < text.Length && text[look] == '='
                    && (look + 1 >= text.Length || text[look + 1] != '='))
                {
                    if (ident == "GameData") info.HasGameData = true;
                    if (ident == "RegionData") info.HasRegionData = true;
                }

                expectValue = false;
                lastSignificant = ident[^1];
                continue;
            }

            rewrite?.Append(c);
            i++;
            expectValue = false;
            lastSignificant = c;
        }

        info.ContentLength = content;
        if (depth != 0 || (expectValue && lastSignificant == '='))
        {
            info.Damaged = true;
            return false;
        }
        return true;
    }

    static bool SkipComment(string text, ref int i, StringBuilder? rewrite, ref ScanInfo info)
    {
        // i points at the first '-'.
        var after = i + 2;
        if (after < text.Length && text[after] == '[' && TryLongBracketOpen(text, after, out var eq, out var openLen))
        {
            i = after;
            return ReadLongBracket(text, ref i, rewrite, eq, openLen, asString: false, ref info);
        }

        rewrite?.Append("--");
        i += 2;
        while (i < text.Length && text[i] != '\n')
        {
            rewrite?.Append(text[i]);
            i++;
        }
        return true;
    }

    static bool ReadShortString(string text, ref int i, StringBuilder? rewrite, char quote, ref ScanInfo info)
    {
        rewrite?.Append(quote);
        i++;
        while (i < text.Length)
        {
            var c = text[i++];
            rewrite?.Append(c);
            if (c == '\\')
            {
                if (i >= text.Length)
                {
                    info.Damaged = true;
                    return false;
                }
                rewrite?.Append(text[i]);
                i++;
                continue;
            }
            if (c == quote) return true;
            if (c == '\n')
            {
                info.Damaged = true;
                return false;
            }
        }
        info.Damaged = true;
        return false;
    }

    static bool TryLongBracketOpen(string text, int i, out int equals, out int openLen)
    {
        equals = 0;
        openLen = 0;
        if (i >= text.Length || text[i] != '[') return false;
        var j = i + 1;
        while (j < text.Length && text[j] == '=') j++;
        if (j >= text.Length || text[j] != '[') return false;
        equals = j - i - 1;
        openLen = j - i + 1;
        return true;
    }

    static bool ReadLongBracket(
        string text, ref int i, StringBuilder? rewrite, int equals, int openLen, bool asString, ref ScanInfo info)
    {
        var start = i;
        i += openLen;
        while (i < text.Length)
        {
            if (text[i] == ']')
            {
                var j = i + 1;
                var n = 0;
                while (j < text.Length && text[j] == '=' && n < equals)
                {
                    j++;
                    n++;
                }
                if (n == equals && j < text.Length && text[j] == ']')
                {
                    i = j + 1;
                    if (rewrite != null)
                    {
                        if (asString) rewrite.Append("\"\"");
                        else rewrite.Append(' ');
                    }
                    return true;
                }
            }
            i++;
        }
        info.Damaged = true;
        i = start;
        return false;
    }

    static bool Closes(char open, char close) =>
        (open == '{' && close == '}')
        || (open == '[' && close == ']')
        || (open == '(' && close == ')');

    static bool IsIdentStart(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_';

    static bool IsIdentPart(char c) => IsIdentStart(c) || (c >= '0' && c <= '9');

    struct ScanInfo
    {
        public bool Damaged;
        public bool HasGameData;
        public bool HasRegionData;
        public int ContentLength;
    }
}
