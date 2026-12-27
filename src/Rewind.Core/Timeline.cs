using System.Globalization;

namespace Rewind;

/// <summary>Pure helpers for filtering snapshot rows and labeling battle branches.</summary>
public static class Timeline
{
    /// <summary>
    /// Filters already scoped rows. Order is preserved and the input is not mutated.
    /// Every whitespace-separated token must match at least one searchable field.
    /// </summary>
    public static List<SnapshotRow> Filter(
        IEnumerable<SnapshotRow> rows, string query, bool pinnedOnly, int? island, DateTime? date)
    {
        var result = new List<SnapshotRow>();
        if (rows == null) return result;

        var tokens = SplitTokens(query);
        DateTime? day = date?.Date;

        foreach (var row in rows)
        {
            if (row == null) continue;
            if (pinnedOnly && !row.IsPinned) continue;
            if (island.HasValue && row.Island != island) continue;
            if (day.HasValue && row.When.Date != day.Value) continue;
            if (tokens.Length > 0 && !MatchesAll(row, tokens)) continue;
            result.Add(row);
        }

        return result;
    }

    /// <summary>
    /// Stable key shared by turns of the same battle. Non-battle rows use their own id.
    /// </summary>
    public static string BattleKey(SnapshotRow row)
    {
        if (row == null) return "";
        if (!SaveNode.IsBattleKind(row.Kind))
            return row.Id ?? "";

        return string.Join("|", new[]
        {
            "battle",
            row.Profile ?? "",
            row.Run ?? "",
            Text(row.Island),
            Text(row.Region),
            row.Mission ?? "",
            row.Name ?? "",
        });
    }

    /// <summary>
    /// Branch codes such as 1, 2, 1.1 for forks inside the same profile and run.
    /// Rows before the first fork are omitted. Input order does not matter.
    /// </summary>
    public static Dictionary<string, string> Branches(IEnumerable<SnapshotRow> rows)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        if (rows == null) return labels;

        var groups = new Dictionary<string, List<SnapshotRow>>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row == null || string.IsNullOrEmpty(row.Id)) continue;
            var key = (row.Profile ?? "") + "\n" + (row.Run ?? "");
            if (!groups.TryGetValue(key, out var list))
            {
                list = new List<SnapshotRow>();
                groups[key] = list;
            }
            list.Add(row);
        }

        foreach (var group in groups.Values)
            LabelGroup(group, labels);

        return labels;
    }

    static void LabelGroup(List<SnapshotRow> group, Dictionary<string, string> labels)
    {
        var byId = new Dictionary<string, SnapshotRow>(StringComparer.Ordinal);
        foreach (var row in group)
        {
            if (!byId.ContainsKey(row.Id))
                byId[row.Id] = row;
        }

        var children = new Dictionary<string, List<SnapshotRow>>(StringComparer.Ordinal);
        var stack = new Stack<(SnapshotRow Node, string Label)>();
        foreach (var row in byId.Values)
        {
            var parent = row.ParentId ?? "";
            if (parent == row.Id || !byId.ContainsKey(parent))
                stack.Push((row, ""));
            else
            {
                if (!children.TryGetValue(parent, out var kids)) children[parent] = kids = new();
                kids.Add(row);
            }
        }

        // A node has at most one parent. Cycles are unreachable from any root.
        while (stack.TryPop(out var pair))
        {
            var (node, label) = pair;
            if (label.Length > 0) labels[node.Id] = label;
            if (!children.TryGetValue(node.Id, out var kids)) continue;
            if (kids.Count > 1) kids.Sort(CompareSiblings);
            for (var i = 0; i < kids.Count; i++)
            {
                string next = kids.Count == 1 ? label :
                    (label.Length > 0 ? label + "." : "") + (i + 1).ToString(CultureInfo.InvariantCulture);
                stack.Push((kids[i], next));
            }
        }
    }

    static int CompareSiblings(SnapshotRow a, SnapshotRow b)
    {
        var cmp = a.When.CompareTo(b.When);
        return cmp != 0 ? cmp : string.CompareOrdinal(a.Id, b.Id);
    }

    static string[] SplitTokens(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
        return query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    static bool MatchesAll(SnapshotRow row, string[] tokens)
    {
        var date = row.When.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        foreach (var token in tokens)
        {
            if (!Contains(row.Note, token)
                && !Contains(row.Name, token)
                && !Contains(row.Mission, token)
                && !Contains(row.Label, token)
                && !Contains(row.Id, token)
                && !Contains(date, token))
                return false;
        }
        return true;
    }

    static bool Contains(string? text, string token) =>
        !string.IsNullOrEmpty(text)
        && text.Contains(token, StringComparison.OrdinalIgnoreCase);

    static string Text(int? value) =>
        value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "";
}
