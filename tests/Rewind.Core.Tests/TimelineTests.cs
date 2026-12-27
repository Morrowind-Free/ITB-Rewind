using Rewind;
using Xunit;

namespace Rewind.Tests;

public class TimelineTests
{
    [Fact]
    public void FilterKeepsOrderAndDoesNotMutate()
    {
        var a = Row("a", note: "keep");
        var b = Row("b", note: "drop");
        var c = Row("c", note: "keep");
        var source = new List<SnapshotRow> { a, b, c };

        var filtered = Timeline.Filter(source, "keep", false, null, null);

        Assert.Equal(new[] { "a", "c" }, filtered.Select(r => r.Id));
        Assert.Equal(3, source.Count);
        Assert.Same(a, source[0]);
    }

    [Fact]
    public void FilterMatchesAllTokensAcrossFields()
    {
        var row = Row("id-9", name: "Accord Repository", mission: "Mission7", label: "Turn 3", note: "hold");
        row.When = new DateTime(2026, 4, 5, 8, 0, 0, DateTimeKind.Local);

        Assert.Single(Timeline.Filter(new[] { row }, "accord mission7 2026-04-05", false, null, null));
        Assert.Empty(Timeline.Filter(new[] { row }, "accord missing", false, null, null));
        Assert.Single(Timeline.Filter(new[] { row }, "ID-9", false, null, null));
    }

    [Fact]
    public void FilterPinnedIslandAndLocalDate()
    {
        var pinned = Row("p", island: 0, protect: true);
        pinned.When = new DateTime(2026, 5, 1, 23, 0, 0, DateTimeKind.Local);
        var noted = Row("n", island: 0, note: "x");
        noted.When = pinned.When;
        var manual = Row("m", island: 0, manual: true);
        manual.When = pinned.When;
        var otherIsland = Row("o", island: 1, protect: true);
        otherIsland.When = pinned.When;
        var otherDay = Row("d", island: 0, protect: true);
        otherDay.When = new DateTime(2026, 5, 2, 1, 0, 0, DateTimeKind.Local);
        var plain = Row("z", island: 0);
        plain.When = pinned.When;

        var rows = new[] { pinned, noted, manual, otherIsland, otherDay, plain };
        var filtered = Timeline.Filter(rows, "", true, 0, new DateTime(2026, 5, 1));

        Assert.Equal(new[] { "p", "n", "m" }, filtered.Select(r => r.Id));
    }

    [Fact]
    public void BattleKeyGroupsSameBattleAndFallsBackToId()
    {
        var t1 = Battle("1", turnKind: "turn_start", name: "Archive");
        var t2 = Battle("2", turnKind: "after_action", name: "Archive");
        var other = Battle("3", turnKind: "turn_start", name: "Archive", mission: "Mission8");
        var menu = Row("menu", kind: "island_map");

        Assert.Equal(Timeline.BattleKey(t1), Timeline.BattleKey(t2));
        Assert.NotEqual(Timeline.BattleKey(t1), Timeline.BattleKey(other));
        Assert.Equal("menu", Timeline.BattleKey(menu));
    }

    [Fact]
    public void BranchesStayEmptyWithoutAFork()
    {
        var a = Row("a", parent: "");
        var b = Row("b", parent: "a");
        var c = Row("c", parent: "b");
        Assert.Empty(Timeline.Branches(new[] { c, a, b }));
    }

    [Fact]
    public void BranchesLabelForksAndInheritSingleChildChains()
    {
        var root = Row("r", parent: "", when: 1);
        var left = Row("a", parent: "r", when: 2);
        var right = Row("b", parent: "r", when: 3);
        var chain = Row("c", parent: "b", when: 4);
        var fork1 = Row("d", parent: "c", when: 5);
        var fork2 = Row("e", parent: "c", when: 6);

        var labels = Timeline.Branches(new[] { fork2, left, root, chain, fork1, right });

        Assert.False(labels.ContainsKey("r"));
        Assert.Equal("1", labels["a"]);
        Assert.Equal("2", labels["b"]);
        Assert.Equal("2", labels["c"]);
        Assert.Equal("2.1", labels["d"]);
        Assert.Equal("2.2", labels["e"]);
    }

    [Fact]
    public void BranchesOrderSiblingsByWhenThenId()
    {
        var root = Row("r", parent: "", when: 1);
        var later = Row("z", parent: "r", when: 3);
        var earlierB = Row("b", parent: "r", when: 2);
        var earlierA = Row("a", parent: "r", when: 2);

        var labels = Timeline.Branches(new[] { later, earlierB, root, earlierA });

        Assert.Equal("1", labels["a"]);
        Assert.Equal("2", labels["b"]);
        Assert.Equal("3", labels["z"]);
    }

    [Fact]
    public void BranchesAreScopedToProfileAndRun()
    {
        var a1 = Row("a1", parent: "", profile: "p1", run: "r1", when: 1);
        var a2 = Row("a2", parent: "", profile: "p1", run: "r1", when: 2);
        var b1 = Row("b1", parent: "", profile: "p2", run: "r1", when: 1);
        var b2 = Row("b2", parent: "b1", profile: "p2", run: "r1", when: 2);

        var labels = Timeline.Branches(new[] { a1, a2, b1, b2 });

        Assert.Empty(labels);
    }

    [Fact]
    public void BranchesHandleMissingParentsDuplicatesAndCycles()
    {
        var missing = Row("m", parent: "gone", when: 1);
        var other = Row("n", parent: "gone", when: 2);
        var dup = Row("m", parent: "gone", when: 9);
        var cycleA = Row("c1", parent: "c2", profile: "cyc", when: 1);
        var cycleB = Row("c2", parent: "c1", profile: "cyc", when: 2);

        var labels = Timeline.Branches(new[] { missing, other, dup, cycleA, cycleB });

        Assert.Empty(labels);
    }

    [Fact]
    public void BranchesHandleHugeDepthWithoutHang()
    {
        var rows = new List<SnapshotRow>();
        rows.Add(Row("n0", parent: "", when: 0));
        for (var i = 1; i <= 4000; i++)
            rows.Add(Row("n" + i, parent: "n" + (i - 1), when: i));
        rows.Add(Row("fork", parent: "n4000", when: 4001));
        rows.Add(Row("side", parent: "n4000", when: 4002));

        var labels = Timeline.Branches(rows);

        Assert.False(labels.ContainsKey("n0"));
        Assert.Equal("1", labels["fork"]);
        Assert.Equal("2", labels["side"]);
        Assert.False(labels.ContainsKey("n4000"));
    }

    static SnapshotRow Row(
        string id,
        string parent = "",
        string note = "",
        string name = "",
        string mission = "",
        string label = "",
        string profile = "p",
        string run = "run",
        string kind = "manual",
        int? island = null,
        bool protect = false,
        bool manual = false,
        int when = 0)
    {
        return new SnapshotRow
        {
            Id = id,
            ParentId = parent,
            Note = note,
            Name = name,
            Mission = mission,
            Label = label,
            Profile = profile,
            Run = run,
            Kind = kind,
            Island = island,
            Protect = protect,
            Manual = manual,
            When = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local).AddMinutes(when),
        };
    }

    static SnapshotRow Battle(string id, string turnKind, string name, string mission = "Mission7")
    {
        var row = Row(id, name: name, mission: mission, kind: turnKind, island: 0);
        row.Region = 3;
        return row;
    }
}
