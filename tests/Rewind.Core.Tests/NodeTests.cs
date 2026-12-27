using Xunit;

namespace Rewind.Tests;

public sealed class NodeTests
{
    static SaveNode Parse(string body)
    {
        var path = Path.Combine(Path.GetTempPath(), "rewind-node-" + Guid.NewGuid().ToString("N") + ".lua");
        File.WriteAllText(path, body);
        try
        {
            return SaveNode.Read(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Reads_the_parts_of_a_battle_save()
    {
        var node = Parse(Fixture.Body());

        Assert.Equal(0, node.Island);
        Assert.Equal(3, node.Region);
        Assert.Equal("Mission7", node.Mission);
        Assert.Equal(3, node.Turn);
        Assert.Equal("Accord Repository", node.Name);
        Assert.Equal("turn_start", node.Kind);
        Assert.Equal(3, node.MechHp);
        Assert.Equal(4, node.EnemyHp);
        Assert.Equal(5, node.Network);
        Assert.Equal("第 1 岛 · Accord Repository · 第 3 回合开始 · 电网 5/7", node.Label);
    }

    [Theory]
    [InlineData("after_action", 2, 1, 0, 0, false, false, false, false)]
    [InlineData("end_turn", 0, 2, 0, 0, false, false, false, false)]
    [InlineData("deploy", 0, 1, 0, 0, true, false, false, false)]
    [InlineData("mission_done", 0, 1, 1, 0, false, false, false, false)]
    [InlineData("shop", 0, 1, 0, 1, false, false, false, true)]
    [InlineData("island_map", 0, 1, 0, 0, false, false, false, true)]
    [InlineData("region_select", 0, 1, 0, 0, false, true, false, false)]
    [InlineData("island_select", 0, 1, 0, 0, false, false, false, true)]
    [InlineData("battle", 0, 1, 0, 0, false, false, true, false)]
    public void Names_each_kind_of_step(string kind, int actions, int team, int state, int storeUndo,
        bool spawn, bool noPlayer, bool noState, bool noBattle)
    {
        var island = kind == "island_select" ? -1 : 0;
        var body = Fixture.Body(actions: actions, team: team, state: state, storeUndo: storeUndo,
            spawn: spawn, noPlayer: noPlayer, noState: noState, noBattle: noBattle, island: island);
        Assert.Equal(kind, Parse(body).Kind);
    }

    [Fact]
    public void Falls_back_to_manual_for_a_file_it_cannot_read()
    {
        Assert.Equal("manual", Parse("nothing = 1").Kind);
    }
}

public sealed class CanonicalHashTests
{
    [Fact]
    public void Ignores_table_order_and_the_time_field()
    {
        using var fixture = new Fixture();
        var first = fixture.Write("Order",
            "GameData = {[\"seed\"] = 1, [\"current\"] = {[\"time\"] = 10.5, [\"score\"] = 2, }, [\"mechs\"] = {\"PunchMech\", \"TankMech\", }, }\n"
            + "GAME = {[\"WeaponDeck\"] = {[2] = \"B\", [1] = \"A\", }, [\"PilotDeck\"] = {[2] = \"P\", [1] = \"Q\", }, }\n"
            + "SquadData = {[\"store_undo_size\"] = 0, [\"podRewards\"] = {CreateEffect({cores = 1,}), }, }\n");
        var saved = File.ReadAllText(Path.Combine(first, "saveData.lua"));

        var second = fixture.Write("Order",
            "GameData = {[\"current\"] = {[\"score\"] = 2, [\"time\"] = 99.25, }, [\"mechs\"] = {\"PunchMech\", \"TankMech\", }, [\"seed\"] = 1, }\n"
            + "GAME = {[\"PilotDeck\"] = {[1] = \"Q\", [2] = \"P\", }, [\"WeaponDeck\"] = {[1] = \"A\", [2] = \"B\", }, }\n"
            + "SquadData = {[\"podRewards\"] = {CreateEffect({cores = 1,}), }, [\"store_undo_size\"] = 0, }\n");

        var one = fixture.Store.ContentHash(Path.Combine(first, "saveData.lua"));
        var two = fixture.Store.ContentHash(Path.Combine(second, "saveData.lua"));
        Assert.Equal(one, two);

        File.WriteAllText(Path.Combine(second, "saveData.lua"),
            saved.Replace("\"PunchMech\", \"TankMech\"", "\"TankMech\", \"PunchMech\""));
        var moved = fixture.Store.ContentHash(Path.Combine(second, "saveData.lua"));
        Assert.NotEqual(one, moved);
    }
}
