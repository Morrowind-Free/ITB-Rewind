using System.Globalization;
using System.Text.RegularExpressions;

namespace Rewind.Lua;

/// <summary>Fields of one <c>manifest.lua</c>.</summary>
public sealed class ManifestFields
{
    public string GameVersion = "unknown";
    public string Profile = "";
    public string Kind = "manual";
    public string Run = "";
    public int? Island;
    public int? Region;
    public string Mission = "";
    public int? Turn;
    public int? Team;
    public int? Actions;
    public int? Network;
    public int? NetworkMax;
    public int? Damage;
    public int? MechHp;
    public int? EnemyHp;
    public string Slot = "";
    public string ContentHash = "";
    public string FilesHash = "";
    public string Origin = "";
    public string ParentId = "";
    public string Group = "keep";
    public string RecycleReason = "";
    public bool Protect;
    public string Label = "";
    public string Note = "";
    public string CapturedAt = "";
    public DateTime When;
}

/// <summary>Everything a new snapshot records about itself.</summary>
public sealed class ManifestDraft
{
    public string GameVersion = "unknown";
    public string Profile = "";
    public string Kind = "manual";
    public string Run = "";
    public int? Island;
    public int? Region;
    public string Mission = "";
    public int? Turn;
    public int? Team;
    public int? Actions;
    public int? Network;
    public int? NetworkMax;
    public int? Damage;
    public int? MechHp;
    public int? EnemyHp;
    public string Slot = "";
    public string ContentHash = "";
    public string FilesHash = "";
    public string Origin = "";
    public string ParentId = "";
    public string Label = "";
    public DateTime CapturedAt = DateTime.Now;
}

public static class ManifestFile
{
    const string Timestamp = "yyyy-MM-ddTHH:mm:ss.fff";

    // Only read the scalar assignments that Write emits. Never execute Lua.
    static readonly Regex Assignment = new(
        """(?m)^[ \t]*(?<key>\w+)[ \t]*=[ \t]*(?<value>"(?:\\.|[^"\\\r\n])*"|true|false|nil|-?\d+)""");

    public static ManifestFields Read(string path)
    {
        var text = File.ReadAllText(path).ReplaceLineEndings("\n");
        if (!text.StartsWith("-- Rewind\nreturn {\n", StringComparison.Ordinal) || !text.TrimEnd().EndsWith('}'))
            throw new RewindException("E_MANIFEST", "Invalid or incomplete manifest: " + path);
        var fields = new ManifestFields();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in Assignment.Matches(text))
        {
            var key = match.Groups["key"].Value;
            if (!keys.Add(key)) throw new RewindException("E_MANIFEST", "Duplicate field: " + key);
            var raw = match.Groups["value"].Value;
            if (key == "protect" && raw is not ("true" or "false"))
                throw new RewindException("E_MANIFEST", "Invalid protection flag");
            var value = raw.StartsWith('"') ? LuaText.Unquote(raw[1..^1]) : raw;
            int? number = int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
            switch (key)
            {
                case "game_version": fields.GameVersion = value; break;
                case "profile": fields.Profile = value; break;
                case "kind": fields.Kind = value; break;
                case "mission": fields.Mission = value; break;
                case "label": fields.Label = value; break;
                case "note": fields.Note = value; break;
                case "captured_at": fields.CapturedAt = value; break;
                case "run": fields.Run = value; break;
                case "slot": fields.Slot = value; break;
                case "origin": fields.Origin = value; break;
                case "parent_id": fields.ParentId = value; break;
                case "files_hash": fields.FilesHash = value; break;
                case "content_hash": fields.ContentHash = value; break;
                case "group": fields.Group = value; break;
                case "recycle_reason": fields.RecycleReason = value; break;
                case "protect": fields.Protect = raw == "true"; break;
                case "island": fields.Island = number; break;
                case "region": fields.Region = number; break;
                case "turn": fields.Turn = number; break;
                case "team": fields.Team = number; break;
                case "actions": fields.Actions = number; break;
                case "network": fields.Network = number; break;
                case "network_max": fields.NetworkMax = number; break;
                case "damage": fields.Damage = number; break;
                case "mech_hp": fields.MechHp = number; break;
                case "enemy_hp": fields.EnemyHp = number; break;
            }
        }

        if (fields.Origin is not ("manual" or "auto" or "rotation")
            || !keys.IsSupersetOf(["profile", "kind", "group", "recycle_reason", "protect", "note", "parent_id"])
            || fields.Kind.Length == 0 || fields.Profile.Length == 0
            || (fields.Group, fields.RecycleReason) is not (("keep", "") or ("recycle", "age"))
            || !DateTime.TryParseExact(fields.CapturedAt, Timestamp, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out fields.When))
            throw new RewindException("E_MANIFEST", "Invalid snapshot metadata: " + path);
        if (fields.FilesHash.Length != 64 || fields.ContentHash.Length != 64)
            throw new RewindException("E_SNAPSHOT_HASH", "Missing or invalid snapshot checksum");
        return fields;
    }

    public static void Write(string path, ManifestDraft draft)
    {
        var captured = draft.CapturedAt.ToString(Timestamp, CultureInfo.InvariantCulture);
        var lines = new[]
        {
            "-- Rewind",
            "return {",
            "  game_version = " + LuaText.Quote(draft.GameVersion) + ",",
            "  profile = " + LuaText.Quote(draft.Profile) + ",",
            "  kind = " + LuaText.Quote(draft.Kind) + ",",
            "  run = " + LuaText.Quote(draft.Run) + ",",
            "  island = " + LuaText.FormatInt(draft.Island) + ",",
            "  region = " + LuaText.FormatInt(draft.Region) + ",",
            "  mission = " + LuaText.Quote(draft.Mission) + ",",
            "  turn = " + LuaText.FormatInt(draft.Turn) + ",",
            "  team = " + LuaText.FormatInt(draft.Team) + ",",
            "  actions = " + LuaText.FormatInt(draft.Actions) + ",",
            "  network = " + LuaText.FormatInt(draft.Network) + ",",
            "  network_max = " + LuaText.FormatInt(draft.NetworkMax) + ",",
            "  damage = " + LuaText.FormatInt(draft.Damage) + ",",
            "  mech_hp = " + LuaText.FormatInt(draft.MechHp) + ",",
            "  enemy_hp = " + LuaText.FormatInt(draft.EnemyHp) + ",",
            "  slot = " + LuaText.Quote(draft.Slot) + ",",
            "  content_hash = " + LuaText.Quote(draft.ContentHash) + ",",
            "  group = \"keep\",",
            "  recycle_reason = \"\",",
            "  protect = false,",
            "  label = " + LuaText.Quote(draft.Label) + ",",
            "  note = \"\",",
            "  captured_at = " + LuaText.Quote(captured) + ",",
            "  files_hash = " + LuaText.Quote(draft.FilesHash) + ",",
            "  origin = " + LuaText.Quote(draft.Origin) + ",",
            "  parent_id = " + LuaText.Quote(draft.ParentId) + ",",
            "}",
            "",
        };
        FileUpdate.WriteText(path, string.Join("\n", lines));
    }

    public static void SetAssignment(string path, string name, string luaValue) =>
        Update(path, new() { [name] = luaValue });

    static void Update(string path, Dictionary<string, string> edits)
    {
        if (!File.Exists(path)) throw new RewindException("E_MANIFEST", "No manifest at " + path);
        var text = Assignment.Replace(File.ReadAllText(path), match =>
        {
            if (!edits.Remove(match.Groups["key"].Value, out var value)) return match.Value;
            return match.Value[..(match.Groups["value"].Index - match.Index)] + value;
        });
        if (edits.Count > 0) throw new RewindException("E_MANIFEST", "Missing fields in " + path);
        FileUpdate.WriteText(path, text);
    }

    public static void SetPlacement(string snapshotDirectory, string group, string reason, bool protect)
    {
        Update(Path.Combine(snapshotDirectory, "manifest.lua"), new()
        {
            ["group"] = LuaText.Quote(group),
            ["recycle_reason"] = LuaText.Quote(reason),
            ["protect"] = protect ? "true" : "false",
        });
    }

    public static void SetNote(string snapshotDirectory, string? note)
    {
        note = (note ?? "").Trim();
        if (note.Length > RewindInfo.NoteMaxLength) note = note[..RewindInfo.NoteMaxLength];
        if (note.Length > 0 && char.IsHighSurrogate(note[^1])) note = note[..^1];
        SetAssignment(Path.Combine(snapshotDirectory, "manifest.lua"), "note", LuaText.Quote(note));
    }
}
