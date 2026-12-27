using System.Globalization;
using System.Text.RegularExpressions;

namespace Rewind;

/// <summary>What a single <c>saveData.lua</c> was: which island, mission, turn and board.</summary>
public sealed class SaveNode
{
    public int? Island;
    public int? Region;
    public string Mission = "";
    public int? Turn;
    public string Name = "";
    public int? Seed;
    public int? Team;
    public int? Actions;
    public int? BattleState;
    public bool SpawnNeeded;
    public int? Network;
    public int? NetworkMax;
    public int? Damage;
    public int? MechHp;
    public int? EnemyHp;
    public int StoreUndo;
    public string Kind = "manual";
    public string Slot = "";
    public string Label = "";

    public static SaveNode Read(string saveDataPath)
    {
        var node = new SaveNode();
        if (!File.Exists(saveDataPath))
        {
            node.Label = Compose(node);
            return node;
        }

        var text = File.ReadAllText(saveDataPath);
        var regionStart = Lua.LuaText.SectionStart(text, "RegionData");
        if (regionStart < 0)
        {
            node.Label = Compose(node);
            return node;
        }

        var gameData = text[..regionStart];
        var gameStart = Lua.LuaText.SectionStart(text, "GAME");
        if (gameStart <= regionStart) gameStart = text.Length;
        var regionText = text.Substring(regionStart, gameStart - regionStart);

        var squadText = "";
        var squadStart = Lua.LuaText.SectionStart(text, "SquadData");
        if (squadStart >= 0) squadText = text[squadStart..];

        node.Seed = Rewind.Lua.LuaText.ReadInt(gameData, "seed");
        node.Network = Rewind.Lua.LuaText.ReadInt(gameData, "network");
        node.NetworkMax = Rewind.Lua.LuaText.ReadInt(gameData, "networkMax");
        node.Damage = Rewind.Lua.LuaText.ReadInt(gameData, "damage");
        node.Island = Rewind.Lua.LuaText.ReadInt(regionText, "island");

        var storeUndo = Rewind.Lua.LuaText.ReadInt(squadText, "store_undo_size");
        if (storeUndo.HasValue) node.StoreUndo = storeUndo.Value;

        var battle = Rewind.Lua.LuaText.ReadInt(regionText, "iBattleRegion");
        var block = "";
        if (battle.HasValue)
        {
            node.Region = battle;
            var marker = "[\"region" + battle.Value.ToString(CultureInfo.InvariantCulture) + "\"]";
            var start = regionText.IndexOf(marker, StringComparison.Ordinal);
            if (start >= 0)
            {
                var nextRegion = regionText.IndexOf("[\"region", start + marker.Length, StringComparison.Ordinal);
                var nextBattle = regionText.IndexOf("[\"iBattleRegion\"]", start + marker.Length, StringComparison.Ordinal);
                var end = regionText.Length;
                if (nextRegion >= 0) end = Math.Min(end, nextRegion);
                if (nextBattle >= 0) end = Math.Min(end, nextBattle);
                block = regionText.Substring(start, end - start);

                var mission = Regex.Match(block, "\\[\"mission\"\\]\\s*=\\s*\"([^\"]*)\"");
                if (mission.Success) node.Mission = mission.Groups[1].Value;

                node.Turn = Rewind.Lua.LuaText.ReadInt(block, "iCurrentTurn");
                node.Team = Rewind.Lua.LuaText.ReadInt(block, "iTeamTurn");
                node.Actions = Rewind.Lua.LuaText.ReadInt(block, "actions");
                node.BattleState = Rewind.Lua.LuaText.ReadInt(block, "iState");

                var spawn = Regex.Match(block, "\\[\"spawn_needed\"\\]\\s*=\\s*(true|false)");
                if (spawn.Success) node.SpawnNeeded = spawn.Groups[1].Value == "true";

                var names = Regex.Matches(block, "\\[\"state\"\\]\\s*=\\s*\\d+,\\s*\\[\"name\"\\]\\s*=\\s*\"([^\"]*)\"");
                if (names.Count > 0) node.Name = names[^1].Groups[1].Value;

                node.MechHp = PawnHealth(block, true);
                node.EnemyHp = PawnHealth(block, false);
            }
        }

        var actions = node.Actions ?? 0;
        var hasPlayer = block.Contains("[\"player\"]", StringComparison.Ordinal);

        if (!node.Island.HasValue) node.Kind = "manual";
        else if (node.Island.Value < 0) node.Kind = "island_select";
        else if (!node.Region.HasValue) node.Kind = "island_map";
        else if (!hasPlayer) node.Kind = "region_select";
        else if (node.SpawnNeeded) node.Kind = "deploy";
        else if (node.BattleState == 0 && node.Team == 1 && actions == 0) node.Kind = "turn_start";
        else if (node.BattleState == 0 && node.Team == 1) node.Kind = "after_action";
        else if (node.BattleState == 0) node.Kind = "end_turn";
        else if (node.BattleState.HasValue) node.Kind = "mission_done";
        else node.Kind = "battle";

        if (node.Kind == "island_map" && node.StoreUndo > 0) node.Kind = "shop";

        var seed = node.Seed?.ToString(CultureInfo.InvariantCulture) ?? "x";
        if (IsBattleKind(node.Kind))
        {
            node.Slot = string.Join("|", new[]
            {
                seed,
                Text(node.Island),
                Text(node.Region),
                node.Mission,
                Text(node.Turn),
                Text(node.Team),
                Text(node.Actions),
                node.Kind,
            });
        }
        else
        {
            node.Slot = string.Join("|", new[] { seed, Text(node.Island), node.Kind });
        }

        node.Label = Compose(node);
        return node;
    }

    public static bool IsBattleKind(string? kind) => kind is
        "deploy" or "turn_start" or "after_action" or "end_turn" or "mission_done" or "battle" or "region_select";

    static string Text(int? value) =>
        value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "";

    static int? PawnHealth(string block, bool mech)
    {
        if (block.Length == 0) return null;
        var parts = Regex.Split(block, "\\[\"pawn\\d+\"\\]\\s*=\\s*\\{");
        long sum = 0;
        var count = 0;
        for (var i = 1; i < parts.Length; i++)
        {
            var head = parts[i];
            var cut = head.IndexOf("[\"undo_state\"]", StringComparison.Ordinal);
            if (cut >= 0) head = head[..cut];

            var isMech = Regex.IsMatch(head, "\\[\"mech\"\\]\\s*=\\s*true");
            if (isMech != mech) continue;

            if (!mech)
            {
                var team = Regex.Match(head, "\\[\"iTeamId\"\\]\\s*=\\s*(-?\\d+)");
                if (!int.TryParse(team.Groups[1].Value, CultureInfo.InvariantCulture, out var teamId) || teamId == 1) continue;
            }

            var health = Regex.Match(head, "\\[\"health\"\\]\\s*=\\s*(-?\\d+)");
            if (!health.Success) continue;
            if (!int.TryParse(health.Groups[1].Value, CultureInfo.InvariantCulture, out var hp)) return null;
            sum += hp;
            count++;
        }
        return count == 0 || sum is > int.MaxValue or < int.MinValue ? null : (int)sum;
    }

    /// <summary>The one-line summary written into the manifest, kept in the same wording as v1.</summary>
    public static string Compose(SaveNode? summary = null)
    {
        summary ??= new SaveNode();
        var parts = new List<string>();
        var kind = summary.Kind ?? "";
        if (kind == "island_select") parts.Add("选岛");
        else if (summary.Island is >= 0) parts.Add("第 " + (summary.Island!.Value + 1).ToString(CultureInfo.InvariantCulture) + " 岛");
        if (!string.IsNullOrEmpty(summary.Name)) parts.Add(summary.Name);

        switch (kind)
        {
            case "turn_start":
                if (summary.Turn.HasValue) parts.Add("第 " + summary.Turn.Value.ToString(CultureInfo.InvariantCulture) + " 回合开始");
                break;
            case "after_action":
                if (summary.Turn.HasValue)
                    parts.Add("第 " + summary.Turn.Value.ToString(CultureInfo.InvariantCulture) + " 回合 · 第 "
                        + (summary.Actions ?? 0).ToString(CultureInfo.InvariantCulture) + " 次行动后");
                break;
            case "end_turn":
                if (summary.Turn.HasValue) parts.Add("第 " + summary.Turn.Value.ToString(CultureInfo.InvariantCulture) + " 回合 · 敌方结算");
                break;
            case "deploy":
                parts.Add("部署");
                break;
            case "region_select":
                parts.Add("选区域");
                break;
            case "island_map":
                parts.Add("岛屿地图");
                break;
            case "shop":
                parts.Add("商店");
                break;
            case "mission_done":
                if (summary.Turn.HasValue) parts.Add("第 " + summary.Turn.Value.ToString(CultureInfo.InvariantCulture) + " 回合结算");
                break;
            default:
                if (summary.Turn.HasValue) parts.Add("第 " + summary.Turn.Value.ToString(CultureInfo.InvariantCulture) + " 回合");
                break;
        }

        if (summary.Network.HasValue && summary.NetworkMax.HasValue)
        {
            parts.Add("电网 " + summary.Network.Value.ToString(CultureInfo.InvariantCulture)
                + "/" + summary.NetworkMax.Value.ToString(CultureInfo.InvariantCulture));
        }
        return parts.Count == 0 ? "手动存档" : string.Join(" · ", parts);
    }
}
