using System.Globalization;
using System.Text.RegularExpressions;

namespace Rewind;

/// <summary>
/// For attempts that share a battle node, works out the one fact that tells this row apart
/// from the others, so the list can print "can undo", "pod 4,3", "enemy moved" and so on.
/// </summary>
public static class SnapshotMarks
{
    static readonly string[] BattleFacts = { "Undo", "Pod", "Units", "Spawn", "Region" };

    public static void Apply(IReadOnlyList<SnapshotRow> rows, Func<string, BoardFace>? read = null)
    {
        read ??= BoardFace.Read;
        foreach (var row in rows) row.Mark = "";

        var buckets = new Dictionary<string, List<SnapshotRow>>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.IsRecycled || string.IsNullOrEmpty(row.Slot) || string.IsNullOrEmpty(row.Path)) continue;
            var key = row.Profile + "|" + row.Run + "|" + row.Slot;
            if (!buckets.TryGetValue(key, out var list))
            {
                list = new List<SnapshotRow>();
                buckets[key] = list;
            }
            list.Add(row);
        }

        foreach (var group in buckets.Values)
        {
            if (group.Count < 2) continue;
            // Most steps are unique. Only read the board for rows that actually need comparison.
            var faces = new Dictionary<string, BoardFace>(StringComparer.Ordinal);
            foreach (var step in group)
            {
                try { faces[step.Path] = read(step.Path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or RewindException)
                {
                    faces[step.Path] = BoardFace.Empty;
                }
            }
            var facts = SaveNode.IsBattleKind(group[0].Kind) ? BattleFacts : new[] { "Region" };

            var varying = facts.Where(fact => faces.Values.Select(face => face.Value(fact))
                .Distinct(StringComparer.Ordinal).Skip(1).Any()).ToArray();
            if (varying.Length == 0) continue;
            foreach (var row in group)
            {
                var shown = new List<string>();
                var tokens = new List<string>();
                var mine = faces[row.Path];

                foreach (var fact in varying)
                {
                    var others = new List<string>();
                    foreach (var other in group)
                    {
                        if (other.Path == row.Path) continue;
                        var same = shown.All(f => faces[other.Path].Value(f) == mine.Value(f));
                        if (same) others.Add(faces[other.Path].Value(fact));
                    }

                    var token = MarkToken(mine, fact, others);
                    if (token.Length > 0) tokens.Add(token);
                    shown.Add(fact);

                    var unique = true;
                    foreach (var other in group)
                    {
                        if (other.Path == row.Path) continue;
                        var same = shown.All(f => faces[other.Path].Value(f) == mine.Value(f));
                        if (!same) continue;
                        unique = false;
                        break;
                    }
                    if (unique) break;
                }

                row.Mark = string.Join("|", tokens);
            }
        }
    }

    static string MarkToken(BoardFace face, string fact, List<string> others)
    {
        switch (fact)
        {
            case "Undo":
                return face.Undo ? "undo" : "noundo";

            case "Pod":
                return face.Pod.Length > 0 ? "pod:" + face.Pod : "";

            case "Spawn":
                {
                    var mine = Split(face.Spawn);
                    foreach (var point in mine)
                    {
                        if (others.Any(other => Split(other).Contains(point, StringComparer.Ordinal))) continue;
                        return "spawn:" + point;
                    }
                    return mine.Count > 0 ? "spawn:" + mine[0] : "";
                }

            case "Units":
                {
                    foreach (var token in Split(face.Units))
                    {
                        if (others.Any(other => Split(other).Contains(token, StringComparer.Ordinal))) continue;
                        var place = Regex.Match(token, "@(-?\\d+),(-?\\d+)#");
                        var kind = Regex.Match(token, "^([^@]+)@");
                        if (!place.Success) continue;

                        var cell = place.Groups[1].Value + "," + place.Groups[2].Value;
                        var shared = others.Any(other => other.Contains("@" + cell + "#", StringComparison.Ordinal));
                        if (shared && kind.Success)
                        {
                            var hp = Regex.Match(token, "#(-?\\d+)$");
                            return hp.Success
                                ? "kind:" + kind.Groups[1].Value + ":" + hp.Groups[1].Value
                                : "kind:" + kind.Groups[1].Value;
                        }
                        return "at:" + cell;
                    }
                    return "";
                }

            case "Region":
                {
                    foreach (var token in Split(face.Region))
                    {
                        if (others.Any(other => Split(other).Contains(token, StringComparer.Ordinal))) continue;
                        var cut = token.IndexOf('=');
                        if (cut > 0) return "region:" + token[..cut] + ":" + token[(cut + 1)..];
                    }
                    return "";
                }
        }
        return "";
    }

    static List<string> Split(string text)
    {
        var list = new List<string>();
        foreach (var part in (text ?? "").Split(';'))
        {
            if (part.Length > 0) list.Add(part);
        }
        return list;
    }

    /// <summary>Turns a stored <c>Mark</c> code into words, one per differing fact.</summary>
    public static List<(string Kind, string A, string B)> Parse(string? code)
    {
        var list = new List<(string, string, string)>();
        if (string.IsNullOrEmpty(code)) return list;
        foreach (var part in code!.Split('|'))
        {
            if (part == "undo" || part == "noundo" || part.Length == 0)
            {
                list.Add((part, "", ""));
                continue;
            }
            var cut = part.IndexOf(':');
            if (cut < 0) continue;
            var kind = part[..cut];
            var body = part[(cut + 1)..];
            var comma = body.IndexOf(',');
            if (comma > 0 && kind is "pod" or "at" or "spawn")
            {
                list.Add((kind, body[..comma], body[(comma + 1)..]));
                continue;
            }
            if (kind == "kind")
            {
                var last = body.LastIndexOf(':');
                if (last > 0) list.Add((kind, body[..last], body[(last + 1)..]));
                else list.Add((kind, body, ""));
                continue;
            }
            if (kind == "region")
            {
                var last = body.LastIndexOf(':');
                if (last > 0 && int.TryParse(body[(last + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                {
                    list.Add((kind, body[..last], body[(last + 1)..]));
                }
                else
                {
                    list.Add((kind, body, ""));
                }
                continue;
            }
            list.Add((kind, body, ""));
        }
        return list;
    }
}
