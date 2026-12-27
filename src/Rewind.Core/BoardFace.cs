using System.Text.RegularExpressions;

namespace Rewind;

/// <summary>The parts of a board two attempts can differ in, extracted from a save.</summary>
public sealed class BoardFace
{
    public bool Undo;
    public string Pod = "";
    public string Units = "";
    public string Spawn = "";
    public string Region = "";

    public string Value(string fact) => fact switch
    {
        "Undo" => Undo ? "True" : "False",
        "Pod" => Pod,
        "Units" => Units,
        "Spawn" => Spawn,
        "Region" => Region,
        _ => "",
    };

    public static BoardFace Empty => new();

    public static BoardFace Read(string saveDataPath)
    {
        if (string.IsNullOrEmpty(saveDataPath) || !File.Exists(saveDataPath)) return Empty;
        var text = File.ReadAllText(saveDataPath);
        var block = BattleSlice(text);
        var face = new BoardFace();

        if (block.Length > 0)
        {
            var parts = Regex.Split(block, "\\[\"pawn\\d+\"\\]\\s*=\\s*\\{");
            var units = new List<string>();
            for (var i = 1; i < parts.Length; i++)
            {
                var chunk = parts[i];
                var head = chunk;
                var cut = head.IndexOf("[\"undo_state\"]", StringComparison.Ordinal);
                if (cut >= 0) head = head[..cut];

                var type = Regex.Match(head, "\\[\"type\"\\]\\s*=\\s*\"([^\"]*)\"");
                var place = Regex.Match(chunk, "\\[\"location\"\\]\\s*=\\s*Point\\(\\s*(-?\\d+)\\s*,\\s*(-?\\d+)\\s*\\)");
                if (!type.Success || type.Groups[1].Value.Length == 0 || !place.Success) continue;

                var health = Regex.Match(head, "\\[\"health\"\\]\\s*=\\s*(-?\\d+)");
                var hp = health.Success ? health.Groups[1].Value : "0";
                units.Add(type.Groups[1].Value + "@" + place.Groups[1].Value + "," + place.Groups[2].Value + "#" + hp);

                if (Regex.IsMatch(chunk, "\\[\"undo_ready\"\\]\\s*=\\s*true")
                    || Regex.IsMatch(chunk, "\\[\"undoReady\"\\]\\s*=\\s*true"))
                {
                    face.Undo = true;
                }
            }
            units.Sort(StringComparer.Ordinal);
            face.Units = string.Join(";", units);
        }

        var pod = Regex.Match(block, "\\[\"pod\"\\]\\s*=\\s*Point\\(\\s*(-?\\d+)\\s*,\\s*(-?\\d+)\\s*\\)");
        if (pod.Success) face.Pod = pod.Groups[1].Value + "," + pod.Groups[2].Value;

        var spawn = Regex.Match(block, "\\[\"spawn_points\"\\]\\s*=\\s*\\{([^}]*)\\}");
        if (spawn.Success) face.Spawn = PointList(spawn.Groups[1].Value);

        face.Region = RegionFace(text);
        return face;
    }

    public static string BattleSlice(string text)
    {
        var regionStart = Lua.LuaText.SectionStart(text, "RegionData");
        if (regionStart < 0) return "";
        var gameStart = Lua.LuaText.SectionStart(text, "GAME");
        if (gameStart <= regionStart) gameStart = text.Length;
        var regionText = text.Substring(regionStart, gameStart - regionStart);

        var battle = Rewind.Lua.LuaText.ReadInt(regionText, "iBattleRegion");
        if (!battle.HasValue) return "";
        var marker = "[\"region" + battle.Value + "\"]";
        var start = regionText.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0) return "";

        var nextRegion = regionText.IndexOf("[\"region", start + marker.Length, StringComparison.Ordinal);
        var nextBattle = regionText.IndexOf("[\"iBattleRegion\"]", start + marker.Length, StringComparison.Ordinal);
        var end = regionText.Length;
        if (nextRegion >= 0) end = Math.Min(end, nextRegion);
        if (nextBattle >= 0) end = Math.Min(end, nextBattle);
        return regionText.Substring(start, end - start);
    }

    public static string PointList(string text)
    {
        var points = new List<string>();
        foreach (Match hit in Regex.Matches(text, "Point\\(\\s*(-?\\d+)\\s*,\\s*(-?\\d+)\\s*\\)"))
        {
            points.Add(hit.Groups[1].Value + "," + hit.Groups[2].Value);
        }
        return string.Join(";", points);
    }

    public static string RegionFace(string text)
    {
        var rows = new List<string>();
        var index = 0;
        while (true)
        {
            var start = text.IndexOf("[\"region", index, StringComparison.Ordinal);
            if (start < 0) break;
            var from = start + 8;
            var next = text.IndexOf("[\"region", from, StringComparison.Ordinal);
            if (next < 0) next = text.Length;
            var battle = text.IndexOf("[\"iBattleRegion\"]", from, StringComparison.Ordinal);
            if (battle >= 0 && battle < next) next = battle;

            var chunk = text.Substring(start, next - start);
            var found = Regex.Matches(chunk, "\\[\"state\"\\]\\s*=\\s*(\\d+),\\s*\\[\"name\"\\]\\s*=\\s*\"([^\"]*)\"");
            if (found.Count > 0)
            {
                var last = found[^1];
                rows.Add(last.Groups[2].Value + "=" + last.Groups[1].Value);
            }
            if (next <= start) break;
            index = next;
        }
        rows.Sort(StringComparer.Ordinal);
        return string.Join(";", rows);
    }
}
