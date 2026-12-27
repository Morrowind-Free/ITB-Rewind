using Rewind.Lua;
using Xunit;

namespace Rewind.Tests;

public sealed class RecoveryTests
{
    [Fact]
    public void Identical_board_does_not_hide_changes_to_other_files()
    {
        using var f = new Fixture();
        var dir = f.Write("A", Fixture.Body(), "undo = {}");
        f.Store.Capture(dir);
        File.AppendAllText(Path.Combine(dir, "profile.lua"), "\n");
        Assert.Equal(CaptureState.Created, f.Store.Capture(dir).State);
        File.Delete(Path.Combine(dir, "undoSave.lua"));
        var last = f.Store.Capture(dir);
        Assert.Equal(CaptureState.Created, last.State);
        Assert.Equal(last.Path, f.Store.Capture(dir, manual: true).Path);
        var rows = f.Store.List();
        Assert.Equal(3, rows.Count);
        Assert.Single(rows.Select(row => row.Hash).Distinct());
        Assert.Equal(3, rows.Select(row => row.FilesHash).Distinct().Count());
        Assert.Equal(last.Path, Assert.Single(rows, r => r.Manual && r.IsPinned).Path);
    }

    [Fact]
    public void Undo_preserves_stale_files_and_checks_backup_integrity()
    {
        using var f = new Fixture();
        var profile = f.Write("A", Fixture.Body(turn: 1), "undo = {}");
        var first = f.Store.Capture(profile).Path!;
        f.Write("A", Fixture.Body(turn: 2));
        var old = Path.Combine(profile, "saveData.lua.old");
        File.WriteAllText(old, "stale");
        var service = f.Restore;
        service.Restore(first);
        var backup = Assert.Single(service.Backups());
        Assert.Equal(SaveHealth.Normal, backup.Health);
        Assert.Equal(2, backup.Turn);
        Assert.False(File.Exists(old));
        Assert.Throws<RewindException>(() => service.RestoreBackup(backup.Path, "profile_B"));
        service.RestoreBackup(backup.Path, backup.Profile);
        Assert.Equal("stale", File.ReadAllText(old));
        Assert.Equal(Fixture.Body(turn: 2), File.ReadAllText(Path.Combine(profile, "saveData.lua")));
        Assert.False(File.Exists(Path.Combine(profile, "undoSave.lua")));
        Assert.Equal(2, service.Backups().Count);
        File.WriteAllText(Path.Combine(backup.Path, "saveData.lua.old"), "modified");
        Assert.Throws<RewindException>(() => service.RestoreBackup(backup.Path, backup.Profile));
        Assert.Equal(SaveHealth.Damaged, service.Backups().Single(r => r.Path == backup.Path).Health);
        Assert.Equal("stale", File.ReadAllText(old));
    }

    [Fact]
    public void Rewind_sets_branch_parent_and_selects_older_run_from_disk()
    {
        using var f = new Fixture();
        string Keep(int turn, int seed = 100) => f.Store.Capture(f.Write("A", Fixture.Body(turn: turn, seed: seed))).Path!;
        var root = Keep(1);
        var child = Keep(2);
        Keep(1, 777);
        f.Restore.Restore(root);
        using var session = f.Session();
        var state = session.Sync();
        Assert.Equal("100", Assert.Single(state.Profiles).CurrentRun);
        Assert.Equal(root, Assert.Single(state.Rows, r => r.Current).Path);
        var fork = Keep(3);
        var rows = f.Store.List();
        var id = rows.Single(r => r.Path == root).Id;
        var a = rows.Single(r => r.Path == child);
        var b = rows.Single(r => r.Path == fork);
        Assert.Equal(id, a.ParentId);
        Assert.Equal(id, b.ParentId);
        Assert.Equal("1", a.Branch);
        Assert.Equal("2", b.Branch);
    }

    [Fact]
    public void Trash_stays_deleted_until_explicit_recovery()
    {
        using var f = new Fixture();
        var profile = f.Write("A", Fixture.Body());
        var point = f.Store.Capture(profile).Path!;
        f.Store.Trash(point);
        Assert.Null(f.Store.Capture(profile).Path);
        Assert.True(Assert.Single(f.Store.List()).IsRecycled);
        Assert.Throws<RewindException>(() => f.Restore.Restore(point));
        f.Store.Recover(point);
        Assert.False(Assert.Single(f.Store.List()).IsRecycled);
        f.Store.Trash(point);
        File.WriteAllText(Path.Combine(point, "custom.txt"), "user data");
        Assert.Throws<RewindException>(() => f.Store.RemoveSnapshot(point));
        Assert.True(Directory.Exists(point));
    }

    [Fact]
    public void Manual_pin_and_disk_steps_survive_retention()
    {
        using var f = new Fixture();
        for (var i = 1; i <= 5; i++)
        {
            var point = f.Store.Capture(f.Write("A", Fixture.Body(turn: i)), manual: i == 1).Path!;
            if (i == 2) f.Store.SetProtected(point, true);
            ManifestFile.SetAssignment(Path.Combine(point, "manifest.lua"), "captured_at", $"\"2000-01-0{i}T00:00:00.000\"");
        }
        f.Write("A", Fixture.Body(turn: 3));
        Assert.Equal(0, f.Store.Retention(0));
        Assert.Equal(1, f.Store.Retention(30));
        var expired = Assert.Single(f.Store.List(), r => r.IsRecycled);
        Assert.Equal(4, expired.Turn);
        f.Store.Recover(expired.Path);
        Assert.Equal(0, f.Store.Retention(30));
    }

    [Fact]
    public void Truncation_is_refused_but_unknown_formats_remain_visible()
    {
        using var f = new Fixture();
        var profile = f.Write("A", "GameData = {");
        Assert.Throws<RewindException>(() => f.Store.Capture(profile));
        var point = f.Store.Capture(f.Write("A", "ModData = {}")).Path!;
        Assert.Equal(SaveHealth.Unverified, Assert.Single(f.Store.List()).Health);
        File.Delete(Path.Combine(point, "manifest.lua"));
        Assert.Equal(SaveHealth.Damaged, Assert.Single(f.Store.List()).Health);
        Assert.Throws<RewindException>(() => f.Restore.Restore(point));
    }

    [Fact]
    public void Recording_can_pause_and_resume_and_watch_auxiliary_files()
    {
        using var f = new Fixture();
        var dir = f.Write("A", Fixture.Body());
        using var session = f.Session();
        session.Configure(false, 0);
        Assert.Empty(session.Sync().Rows);
        session.Configure(true, 0);
        Assert.Empty(session.Sync().Rows);
        File.WriteAllText(Path.Combine(dir, "undoSave.lua"), "undo = {}");
        Assert.Single(session.Sync().Rows);
        File.Delete(Path.Combine(dir, "undoSave.lua"));
        Assert.Equal(2, session.Sync().Rows.Count);
        session.Configure(false, 0);
        f.Write("A", Fixture.Body(turn: 4));
        Assert.Equal(2, session.Sync().Rows.Count);
        Assert.Equal(CaptureState.Created, session.Capture("profile_A").State);
        Assert.Equal(3, session.Sync().Rows.Count);
    }

    [Fact]
    public void Preferences_and_folder_choice_round_trip()
    {
        using var f = new Fixture();
        var ui = new UiState { AutoCapture = false, RetentionDays = 90 };
        ui.Save(f.Paths.UiStatePath);
        var saved = UiState.Load(f.Paths.UiStatePath);
        Assert.False(saved.AutoCapture);
        Assert.Equal(90, saved.RetentionDays);
        using var session = f.Session();
        Assert.Throws<RewindException>(() => session.SelectFolder(false, f.DataRoot));
        var other = Directory.CreateDirectory(Path.Combine(f.Root, "other")).FullName;
        File.WriteAllText(Path.Combine(other, "settings.lua"), "settings = {}");
        session.SelectFolder(false, other);
        Assert.Equal(other, session.SaveFolder);
        Assert.Equal(other, File.ReadAllText(f.Paths.SaveRootNotePath).Trim());
    }
}
