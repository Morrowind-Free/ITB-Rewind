using System.Text;

namespace Rewind;

/// <summary>Reads the game's own pawn names from <c>scripts/localization</c>, so marks say "Scorpion" rather than "Scorpion".</summary>
public static class PawnNames
{
    static readonly Dictionary<string, string> Folders = new(StringComparer.Ordinal)
    {
        ["zh"] = "chinese",
        ["zh-TW"] = "chinese_traditional",
        ["ja"] = "japanese",
        ["ko"] = "korean",
        ["th"] = "thai",
        ["ar"] = "arabic",
    };

    static readonly Dictionary<string, int> Columns = new(StringComparer.Ordinal)
    {
        ["en"] = 1,
        ["fr"] = 2,
        ["de"] = 3,
        ["it"] = 4,
        ["pl"] = 5,
        ["pt"] = 6,
        ["ru"] = 7,
        ["es"] = 8,
        ["es-MX"] = 9,
        ["sv"] = 10,
        ["tr"] = 11,
    };

    static readonly object Gate = new();
    static string cachedLang = "\0";
    static string cachedRoot = "\0";
    static Dictionary<string, string> names = new(StringComparer.Ordinal);

    public static string Label(string lang, string? gameRoot, string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        lock (Gate)
        {
            Ensure(lang, gameRoot);
            return names.TryGetValue(id, out var text) && text.Length > 0 ? text : id;
        }
    }

    static void Ensure(string lang, string? gameRoot)
    {
        lang ??= "en";
        gameRoot ??= "";
        if (lang == cachedLang && gameRoot == cachedRoot) return;
        cachedLang = lang;
        cachedRoot = gameRoot;
        names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (gameRoot.Length == 0) return;

        var shared = Path.Combine(gameRoot, "scripts", "localization");
        var directory = shared;
        var column = 1;
        if (Folders.TryGetValue(lang, out var folder)) directory = Path.Combine(shared, folder);
        else if (!Columns.TryGetValue(lang, out column)) column = 1;

        var read = ReadFile(Path.Combine(directory, "Pawns.csv"), column);
        read += ReadFile(Path.Combine(directory, "Pawns_ae.csv"), column);
        if (read == 0) Log.Warn("Pawn names were not read: lang=" + lang + " game=" + gameRoot, "names");
    }

    static int ReadFile(string path, int column)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(path, Encoding.UTF8);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }

        var added = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (i == 0 && line.Length > 0 && line[0] == '\uFEFF') line = line[1..];
            var fields = SplitCsv(line);
            if (fields.Length <= column) continue;
            var id = fields[0];
            var name = fields[column];
            if (id.Length == 0 || name.Length == 0 || id == "ID") continue;
            if (!IdOk(id)) continue;
            names[id] = name;
            added++;
        }
        return added;
    }

    static bool IdOk(string id)
    {
        foreach (var c in id)
        {
            if (c != '_' && !char.IsLetterOrDigit(c)) return false;
        }
        return true;
    }

    static string[] SplitCsv(string line)
    {
        if (line.Length > 0 && line[^1] == '\r') line = line[..^1];
        var fields = new List<string>();
        var buffer = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        buffer.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    buffer.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == ',')
            {
                fields.Add(buffer.ToString());
                buffer.Clear();
            }
            else
            {
                buffer.Append(c);
            }
        }
        fields.Add(buffer.ToString());
        return fields.ToArray();
    }
}
