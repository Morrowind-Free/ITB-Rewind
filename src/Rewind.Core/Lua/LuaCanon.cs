using System.Globalization;
using System.Text;

namespace Rewind.Lua;

/// <summary>
/// Parses the small Lua-subset tables the game writes and prints them back in a canonical order.
/// Two saves that differ only in table order, timestamps, the previous cell or a filled-in
/// environment preview produce the same canonical text, so the snapshot hashes match.
/// </summary>
public static class LuaCanon
{
    public static string Canonical(string text)
    {
        var state = new Reader(text ?? "");
        var sb = new StringBuilder();
        var any = false;
        while (true)
        {
            state.Skip();
            if (state.AtEnd) break;
            var name = state.ReadIdent();
            state.Skip();
            state.Expect('=');
            var value = state.ReadValue();
            if (any) sb.Append('\n');
            any = true;
            sb.Append(name);
            sb.Append('=');
            sb.Append(value);
        }
        return sb.ToString();
    }

    sealed class Reader
    {
        readonly string src;
        int i;

        public Reader(string text)
        {
            src = text;
            if (src.Length > 0 && src[0] == '\uFEFF') i = 1;
        }

        public bool AtEnd => i >= src.Length;

        public void Skip()
        {
            while (i < src.Length)
            {
                var c = src[i];
                if (c is ' ' or '\t' or '\r' or '\n')
                {
                    i++;
                    continue;
                }
                if (c == '-' && i + 1 < src.Length && src[i + 1] == '-')
                {
                    i += 2;
                    while (i < src.Length && src[i] != '\n') i++;
                    continue;
                }
                break;
            }
        }

        public void Expect(char c)
        {
            Skip();
            if (i >= src.Length || src[i] != c) throw Error("Expected " + c);
            i++;
        }

        int depth;

        public string ReadValue()
        {
            if (++depth > 128) throw Error("Save nesting is too deep");
            try { return ReadValueCore(); }
            finally { depth--; }
        }

        string ReadValueCore()
        {
            Skip();
            if (i >= src.Length) throw Error("The file ends where a value should start");
            var c = src[i];
            if (c == '{') return ReadTable();
            if (c == '"') return ReadString();
            if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
            var id = ReadIdent();
            Skip();
            if (i < src.Length && src[i] == '(') return ReadCall(id);
            return id;
        }

        string ReadTable()
        {
            Expect('{');
            var entries = new List<Entry>();
            var ord = 0;
            while (true)
            {
                Skip();
                if (i >= src.Length) throw Error("The table is not closed");
                if (src[i] == '}')
                {
                    i++;
                    break;
                }

                string? sort = null;
                string? keyText = null;
                string? keyName = null;
                if (src[i] == '[')
                {
                    i++;
                    Skip();
                    if (i < src.Length && src[i] == '"')
                    {
                        var quoted = ReadString();
                        keyName = quoted[1..^1];
                        keyText = "[" + quoted + "]";
                        sort = "s:" + keyName;
                    }
                    else
                    {
                        var num = ReadNumber();
                        keyText = "[" + num + "]";
                        sort = long.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iv)
                            ? "n:" + iv.ToString("D12", CultureInfo.InvariantCulture)
                            : "n:" + num;
                    }
                    Skip();
                    Expect(']');
                    Skip();
                    Expect('=');
                }
                else if (IsIdentStart(src[i]))
                {
                    var save = i;
                    var id = ReadIdent();
                    Skip();
                    if (i < src.Length && src[i] == '=')
                    {
                        i++;
                        keyName = id;
                        keyText = id;
                        sort = "i:" + id;
                    }
                    else
                    {
                        i = save;
                    }
                }

                var value = ReadValue();
                if (keyName is "LiveEnvironment" or "Spawner")
                {
                    Skip();
                    if (i < src.Length && src[i] == ',') i++;
                    continue;
                }
                // The clock is not part of the position.
                if (keyName == "time" && value.Length > 0 && (value[0] == '-' || (value[0] >= '0' && value[0] <= '9')))
                {
                    value = "0";
                }

                entries.Add(new Entry
                {
                    Sort = sort,
                    Ord = ord++,
                    Key = keyName,
                    Text = keyText == null ? value : keyText + "=" + value,
                });

                Skip();
                if (i < src.Length && src[i] == ',') i++;
            }

            for (var k = entries.Count - 1; k >= 0; k--)
            {
                if (entries[k].Key == "last_location") entries.RemoveAt(k);
            }
            entries.Sort(CompareEntries);

            var sb = new StringBuilder();
            sb.Append('{');
            for (var k = 0; k < entries.Count; k++)
            {
                if (k > 0) sb.Append(',');
                sb.Append(entries[k].Text);
            }
            sb.Append('}');
            return sb.ToString();
        }

        static int CompareEntries(Entry a, Entry b)
        {
            if (a.Sort == null && b.Sort == null) return a.Ord.CompareTo(b.Ord);
            if (a.Sort == null) return 1;
            if (b.Sort == null) return -1;
            var cmp = string.CompareOrdinal(a.Sort, b.Sort);
            return cmp != 0 ? cmp : a.Ord.CompareTo(b.Ord);
        }

        string ReadCall(string name)
        {
            Expect('(');
            var args = new List<string>();
            Skip();
            if (i < src.Length && src[i] != ')')
            {
                while (true)
                {
                    args.Add(ReadValue());
                    Skip();
                    if (i < src.Length && src[i] == ',')
                    {
                        i++;
                        continue;
                    }
                    break;
                }
            }
            Expect(')');
            var sb = new StringBuilder();
            sb.Append(name).Append('(');
            for (var k = 0; k < args.Count; k++)
            {
                if (k > 0) sb.Append(',');
                sb.Append(args[k]);
            }
            sb.Append(')');
            return sb.ToString();
        }

        string ReadString()
        {
            Expect('"');
            var sb = new StringBuilder();
            sb.Append('"');
            while (i < src.Length)
            {
                var c = src[i++];
                sb.Append(c);
                if (c == '\\')
                {
                    if (i < src.Length) sb.Append(src[i++]);
                    continue;
                }
                if (c == '"') return sb.ToString();
            }
            throw Error("The string is not closed");
        }

        string ReadNumber()
        {
            var start = i;
            if (i < src.Length && src[i] == '-') i++;
            var digits = 0;
            while (i < src.Length && src[i] >= '0' && src[i] <= '9')
            {
                i++;
                digits++;
            }
            if (i < src.Length && src[i] == '.')
            {
                i++;
                while (i < src.Length && src[i] >= '0' && src[i] <= '9')
                {
                    i++;
                    digits++;
                }
            }
            if (digits == 0) throw Error("Not a number");
            return src[start..i];
        }

        internal string ReadIdent()
        {
            if (i >= src.Length || !IsIdentStart(src[i])) throw Error("Not a name");
            var start = i;
            i++;
            while (i < src.Length && IsIdentPart(src[i])) i++;
            return src[start..i];
        }

        static bool IsIdentStart(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_';

        static bool IsIdentPart(char c) => IsIdentStart(c) || (c >= '0' && c <= '9');

        Exception Error(string message)
        {
            var from = Math.Max(0, i - 24);
            var len = Math.Min(48, src.Length - from);
            var snippet = len > 0 ? src.Substring(from, len).Replace('\r', ' ').Replace('\n', ' ') : "";
            return new FormatException(
                message + " @" + i.ToString(CultureInfo.InvariantCulture) + " " + snippet);
        }

        sealed class Entry
        {
            public string? Sort;
            public int Ord;
            public string? Key;
            public string Text = "";
        }
    }
}
