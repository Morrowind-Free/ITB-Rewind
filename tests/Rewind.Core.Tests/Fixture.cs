using System.Globalization;
using System.Text;

namespace Rewind.Tests;

/// <summary>A throw-away data folder and fake saves, so no game is needed.</summary>
public sealed class Fixture : IDisposable
{
    public Fixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "rewind-test-" + Guid.NewGuid().ToString("N"));
        SaveRoot = Path.Combine(Root, "saves");
        DataRoot = Path.Combine(Root, "data");
        Directory.CreateDirectory(SaveRoot);
        Directory.CreateDirectory(DataRoot);
        Paths = new RewindPaths(DataRoot, SaveRoot);
        Paths.EnsureDirectories();
        Store = new SnapshotStore(Paths);
    }

    public string Root { get; }

    public string SaveRoot { get; }

    public string DataRoot { get; }

    public RewindPaths Paths { get; }

    public SnapshotStore Store { get; }

    public RestoreService Restore => new(Paths, Store, () => false);

    public AppSession Session() => new(Paths, new GameHost(
        () => false, (_, _) => null,
        (_, _) => throw new InvalidOperationException("Unexpected game exit"),
        (_, _) => throw new InvalidOperationException("Unexpected game launch")));

    public string Profile(string name)
    {
        var directory = Path.Combine(SaveRoot, "profile_" + name);
        Directory.CreateDirectory(directory);
        if (!File.Exists(Path.Combine(directory, "profile.lua")))
            File.WriteAllText(Path.Combine(directory, "profile.lua"),
                "profile = { [\"visible_name\"] = \"" + name + "\", }");
        return directory;
    }

    public string Write(string profile, string body, string? undo = null)
    {
        var directory = Profile(profile);
        File.WriteAllText(Path.Combine(directory, "saveData.lua"), body);
        var undoPath = Path.Combine(directory, "undoSave.lua");
        if (undo != null) File.WriteAllText(undoPath, undo);
        else if (File.Exists(undoPath)) File.Delete(undoPath);
        return directory;
    }

    public static string Body(
        int network = 5, int max = 7, int damage = 0, int mech = 3, int enemy = 4,
        int turn = 3, int actions = 0, int seed = 100, int island = 0, int region = 3,
        int team = 1, int state = 0, int storeUndo = 0, string mission = "Mission7",
        string name = "Accord Repository", bool spawn = false, bool noPlayer = false,
        bool noState = false, bool noBattle = false)
    {
        var spawnText = spawn ? "true" : "false";
        var stateText = noState ? "" : ", [\"iState\"] = " + state.ToString(CultureInfo.InvariantCulture);
        var player = "[\"player\"] = {[\"iCurrentTurn\"] = " + turn.ToString(CultureInfo.InvariantCulture)
                     + ", [\"iTeamTurn\"] = " + team.ToString(CultureInfo.InvariantCulture) + stateText
                     + ", [\"actions\"] = " + actions.ToString(CultureInfo.InvariantCulture)
                     + ", [\"spawn_needed\"] = " + spawnText + ",\n"
                     + "[\"pawn2\"] = {[\"type\"] = \"PunchMech\", [\"mech\"] = true, [\"iTeamId\"] = 1, [\"health\"] = "
                     + mech.ToString(CultureInfo.InvariantCulture) + ", [\"undo_state\"] = {[\"health\"] = 1, }, },\n"
                     + "[\"pawn5\"] = {[\"type\"] = \"Hornet2\", [\"mech\"] = false, [\"iTeamId\"] = 6, [\"health\"] = "
                     + enemy.ToString(CultureInfo.InvariantCulture) + ", [\"undo_state\"] = {[\"health\"] = 9, }, },\n"
                     + "[\"pawn_count\"] = 2, },\n";
        var regionBlock = noPlayer ? "" : player;
        var battle = noBattle ? "" : "\n[\"iBattleRegion\"] = " + region.ToString(CultureInfo.InvariantCulture);

        var builder = new StringBuilder();
        builder.Append("GameData = {[\"network\"] = ").Append(network.ToString(CultureInfo.InvariantCulture))
            .Append(", [\"networkMax\"] = ").Append(max.ToString(CultureInfo.InvariantCulture))
            .Append(", [\"seed\"] = ").Append(seed.ToString(CultureInfo.InvariantCulture))
            .Append(", [\"current\"] = {[\"damage\"] = ").Append(damage.ToString(CultureInfo.InvariantCulture))
            .Append(", [\"time\"] = 10.5, }, }\n");
        builder.Append("RegionData = {\n[\"island\"] = ").Append(island.ToString(CultureInfo.InvariantCulture))
            .Append(",\n[\"region3\"] = {[\"mission\"] = \"").Append(mission)
            .Append("\", ").Append(regionBlock)
            .Append("[\"state\"] = 1, [\"name\"] = \"").Append(name).Append("\", },\n")
            .Append(battle).Append("\n}\nGAME = {}\n\n");
        builder.Append("SquadData = {[\"RewardClaimed\"] = false, [\"store_undo_size\"] = ")
            .Append(storeUndo.ToString(CultureInfo.InvariantCulture)).Append(", }\n");
        return builder.ToString();
    }

    /// <summary>A real one-pixel PNG, enough to prove the copy happened.</summary>
    public static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
