using Xunit;

namespace Rewind.Tests;

/// <summary>The short difference the list prints next to attempts that share a battle node.</summary>
public sealed class SnapshotMarksTests
{
    static SnapshotRow Row(string path, string slot = "s", string profile = "p", string kind = "turn_start")
        => new() { Id = path, Path = path, Slot = slot, Profile = profile, Kind = kind };

    static BoardFace Face(bool undo = false, string units = "", string pod = "", string spawn = "", string region = "")
        => new() { Undo = undo, Units = units, Pod = pod, Spawn = spawn, Region = region };

    static Func<string, BoardFace> Faces(params (string Path, BoardFace Face)[] pairs)
    {
        var map = pairs.ToDictionary(pair => pair.Path, pair => pair.Face, StringComparer.Ordinal);
        return path => map.TryGetValue(path, out var face) ? face : BoardFace.Empty;
    }

    [Fact]
    public void A_row_on_its_own_gets_no_mark()
    {
        var rows = new[] { Row("a") };

        SnapshotMarks.Apply(rows, Faces(("a", Face())));

        Assert.Equal("", rows[0].Mark);
    }

    [Fact]
    public void Two_attempts_that_differ_in_undo_say_so()
    {
        var rows = new[] { Row("a"), Row("b") };

        SnapshotMarks.Apply(rows, Faces(("a", Face(undo: true)), ("b", Face())));

        Assert.Equal("undo", rows[0].Mark);
        Assert.Equal("noundo", rows[1].Mark);
    }

    [Fact]
    public void Rows_in_two_profiles_never_share_a_bucket()
    {
        var rows = new[] { Row("a", profile: "p1"), Row("b", profile: "p2") };

        SnapshotMarks.Apply(rows, Faces(("a", Face(undo: true)), ("b", Face())));

        Assert.Equal("", rows[0].Mark);
        Assert.Equal("", rows[1].Mark);
    }

    [Fact]
    public void Rows_in_two_slots_never_share_a_bucket()
    {
        var rows = new[] { Row("a", slot: "s1"), Row("b", slot: "s2") };

        SnapshotMarks.Apply(rows, Faces(("a", Face(undo: true)), ("b", Face())));

        Assert.Equal("", rows[0].Mark);
        Assert.Equal("", rows[1].Mark);
    }

    [Fact]
    public void A_recycled_attempt_is_left_alone()
    {
        var rows = new[] { Row("a"), Row("b") };
        rows[1].Group = "recycle";

        SnapshotMarks.Apply(rows, Faces(("a", Face(undo: true)), ("b", Face())));

        Assert.Equal("", rows[0].Mark);
        Assert.Equal("", rows[1].Mark);
    }

    [Fact]
    public void A_unit_that_only_one_attempt_has_is_named_by_its_cell()
    {
        var rows = new[] { Row("a"), Row("b") };

        SnapshotMarks.Apply(rows, Faces(
            ("a", Face(units: "PunchMech@2,3#3")),
            ("b", Face())));

        Assert.Equal("at:2,3", rows[0].Mark);
        Assert.Equal("", rows[1].Mark);
    }

    [Fact]
    public void Two_units_on_one_cell_are_told_apart_by_kind_and_health()
    {
        var rows = new[] { Row("a"), Row("b") };

        SnapshotMarks.Apply(rows, Faces(
            ("a", Face(units: "PunchMech@2,3#3")),
            ("b", Face(units: "Hornet2@2,3#9"))));

        Assert.Equal("kind:PunchMech:3", rows[0].Mark);
        Assert.Equal("kind:Hornet2:9", rows[1].Mark);
    }

    [Fact]
    public void A_different_pod_yields_its_place()
    {
        var rows = new[] { Row("a"), Row("b") };

        SnapshotMarks.Apply(rows, Faces(("a", Face(pod: "4,3")), ("b", Face())));

        Assert.Equal("pod:4,3", rows[0].Mark);
    }

    [Fact]
    public void A_mark_parses_back_into_words()
    {
        var parsed = SnapshotMarks.Parse("undo|pod:4,3|kind:Hornet2:9|at:2,3|region:3:1");

        Assert.Equal(5, parsed.Count);
        Assert.Equal(("undo", "", ""), parsed[0]);
        Assert.Equal(("pod", "4", "3"), parsed[1]);
        Assert.Equal(("kind", "Hornet2", "9"), parsed[2]);
        Assert.Equal(("at", "2", "3"), parsed[3]);
        Assert.Equal(("region", "3", "1"), parsed[4]);
    }

    [Fact]
    public void An_empty_mark_parses_to_nothing()
    {
        Assert.Empty(SnapshotMarks.Parse(""));
        Assert.Empty(SnapshotMarks.Parse(null));
    }

    [Fact]
    public void A_row_whose_save_cannot_be_read_gets_no_mark()
    {
        var rows = new[] { Row("a"), Row("b") };

        SnapshotMarks.Apply(rows, _ => throw new IOException("gone"));

        Assert.Equal("", rows[0].Mark);
        Assert.Equal("", rows[1].Mark);
    }
}
