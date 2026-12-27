using Rewind.Lua;
using Xunit;

namespace Rewind.Tests;

public sealed class PublishGateTests : IDisposable
{
    readonly Fixture f = new();

    public void Dispose() => f.Dispose();

    RestoreService Service => f.Restore;

    [Fact]
    public void Rewind_folders_are_never_live_save_destinations()
    {
        var snapshot = f.Store.Capture(f.Write("A", Fixture.Body())).Path!;
        using var app = f.Session();
        foreach (var root in new[] { f.Paths.SnapshotRoot, f.Paths.BackupRoot, f.DataRoot, f.Paths.IncomingRoot })
        {
            File.WriteAllText(Path.Combine(root, "settings.lua"), "settings = {}");
            Assert.Throws<RewindException>(() => app.SelectFolder(false, root));
            var paths = new RewindPaths(f.DataRoot, root);
            var service = new RestoreService(paths, new SnapshotStore(paths), () => false);
            Assert.Equal("E_SAVE_DIR", Assert.Throws<RewindException>(() => service.Restore(snapshot)).Code);
            Assert.False(File.Exists(Path.Combine(root, "profile_A", "saveData.lua")));
        }
        Assert.Equal(f.SaveRoot, app.SaveFolder);
        Assert.False(File.Exists(f.Paths.SaveRootNotePath));
    }

    [Fact]
    public void A_missing_root_is_not_recreated_by_preflight_or_restore()
    {
        var point = f.Store.Capture(f.Write("A", Fixture.Body())).Path!;
        Directory.Move(f.SaveRoot, Path.Combine(f.Root, "away"));
        Assert.Throws<RewindException>(() => Service.Preflight(point, "profile_A", false));
        Assert.Throws<RewindException>(() => Service.Restore(point));
        Assert.False(Directory.Exists(f.SaveRoot));
    }

    [Fact]
    public void Restore_checks_the_reviewed_bytes_even_with_preserved_timestamps()
    {
        var dir = f.Write("A", Fixture.Body(turn: 2));
        f.Store.Capture(dir);
        var step = Assert.Single(f.Store.List());
        f.Write("A", Fixture.Body(turn: 3));
        var service = Service;
        var review = new RestoreReview(step.FilesHash, step.Health, Assert.Single(service.Profiles()).DiskHash);
        service.Preflight(step.Path, step.Profile, false, review);
        var save = Path.Combine(dir, "saveData.lua");
        var time = File.GetLastWriteTimeUtc(save);
        f.Write("A", Fixture.Body(turn: 4));
        File.SetLastWriteTimeUtc(save, time);
        var ex = Assert.Throws<RewindException>(() => service.Restore(step.Path, review));
        Assert.Equal("E_REVIEW_CHANGED", ex.Code);
        Assert.Equal(Fixture.Body(turn: 4), File.ReadAllText(save));
        Assert.Empty(service.Backups());
    }

    [Fact]
    public void A_changed_warning_level_requires_a_new_confirmation()
    {
        var point = f.Store.Capture(f.Write("A", Fixture.Body())).Path!;
        var step = Assert.Single(f.Store.List());
        var review = new RestoreReview(step.FilesHash, step.Health, step.FilesHash);
        ManifestFile.SetAssignment(Path.Combine(point, "manifest.lua"), "origin", LuaText.Quote("rotation"));
        Assert.Equal(SaveHealth.Unverified, Service.Verify(point));
        Assert.Equal("E_REVIEW_CHANGED", Assert.Throws<RewindException>(() => Service.Restore(point, review)).Code);
    }

    [Fact]
    public void A_profile_with_only_backups_can_still_be_selected()
    {
        var profile = f.Write("A", Fixture.Body());
        Service.BackupProfileFiles(profile);
        Directory.Move(profile, Path.Combine(f.Root, "removed"));
        File.WriteAllText(Path.Combine(f.SaveRoot, "settings.lua"), "settings = {}");
        using var app = f.Session();
        var state = app.Sync();
        Assert.Equal("profile_A", Assert.Single(state.Profiles).Name);
        var row = Assert.Single(state.Backups);
        var review = new RestoreReview(row.FilesHash, row.Health, "");
        Service.Preflight(row.Path, row.Profile, true, review);
        Assert.False(Directory.Exists(profile));
        Service.RestoreBackup(row.Path, row.Profile, review);
        Assert.Equal(Fixture.Body(), File.ReadAllText(Path.Combine(profile, "saveData.lua")));
    }

    [Theory]
    [InlineData("files_hash")]
    [InlineData("content_hash")]
    [InlineData("origin")]
    [InlineData("profile")]
    [InlineData("captured_at")]
    public void Missing_snapshot_metadata_blocks_restore(string key)
    {
        var dir = f.Write("A", Fixture.Body());
        var point = f.Store.Capture(dir).Path!;
        var manifest = Path.Combine(point, "manifest.lua");
        var lines = File.ReadAllLines(manifest);
        File.WriteAllLines(manifest, lines.Where(line => !line.TrimStart().StartsWith(key + " = ", StringComparison.Ordinal)));
        f.Write("A", Fixture.Body(turn: 4));
        Assert.Equal(SaveHealth.Damaged, Assert.Single(f.Store.List()).Health);
        Assert.Throws<RewindException>(() => Service.Restore(point));
        Assert.Equal(Fixture.Body(turn: 4), File.ReadAllText(Path.Combine(dir, "saveData.lua")));
        Assert.Empty(Service.Backups());
    }

    [Fact]
    public void A_backup_without_its_checksum_cannot_be_restored()
    {
        var dir = f.Write("A", Fixture.Body());
        var service = Service;
        service.BackupProfileFiles(dir);
        var backup = service.LastBackup!;
        File.Delete(Path.Combine(backup, "rewind.sha256"));
        f.Write("A", Fixture.Body(turn: 4));
        Assert.Equal(SaveHealth.Damaged, Assert.Single(service.Backups()).Health);
        Assert.Equal("E_SNAPSHOT_HASH", Assert.Throws<RewindException>(() => service.RestoreBackup(backup, "profile_A")).Code);
        Assert.Equal(Fixture.Body(turn: 4), File.ReadAllText(Path.Combine(dir, "saveData.lua")));
    }

    [Fact]
    public void Rotation_cannot_borrow_companions_from_the_next_run()
    {
        var profile = f.Write("A", Fixture.Body(seed: 2), "undo = {}");
        var queued = Path.Combine(f.Paths.IncomingRoot, "old.lua");
        File.WriteAllText(queued, Fixture.Body(seed: 1));
        File.WriteAllText(queued + ".profile", "profile_A");
        var point = Assert.Single(f.Store.ReceiveIncoming(f.Paths.IncomingRoot));
        Assert.False(File.Exists(Path.Combine(point, "profile.lua")));
        Assert.False(File.Exists(Path.Combine(point, "undoSave.lua")));
        Assert.True(Assert.Single(f.Store.List()).Rotated);
        Assert.Equal(SaveHealth.Unverified, Service.Verify(point));
        Service.Restore(point);
        Assert.True(File.Exists(Path.Combine(profile, "profile.lua")));
        Assert.False(File.Exists(Path.Combine(profile, "undoSave.lua")));
    }

    [Fact]
    public void Damaged_queue_files_are_preserved_without_blocking_the_next_poll()
    {
        f.Profile("A");
        var queued = Path.Combine(f.Paths.IncomingRoot, "old.lua");
        File.WriteAllText(queued, "GameData = {");
        File.WriteAllText(queued + ".profile", "profile_A");
        Assert.Empty(f.Store.ReceiveIncoming(f.Paths.IncomingRoot));
        Assert.Equal("GameData = {", File.ReadAllText(queued + ".incomplete"));
        Assert.Empty(f.Store.ReceiveIncoming(f.Paths.IncomingRoot));
    }

    [Theory]
    [InlineData("profile.lua")]
    [InlineData("undoSave.lua")]
    public void Broken_companions_cannot_be_blessed_by_a_fresh_checksum(string name)
    {
        var profile = f.Write("A", Fixture.Body());
        File.WriteAllText(Path.Combine(profile, name), "data = {");
        Assert.Throws<RewindException>(() => f.Store.Capture(profile));
        Assert.Empty(f.Store.List());
    }

    [Fact]
    public void Compact_tables_and_extreme_values_do_not_hide_other_profiles()
    {
        var body = Fixture.Body().Replace("RegionData =", "RegionData=").Replace("[\"health\"] = 3", "[\"health\"] = 9999999999999");
        f.Store.Capture(f.Write("A", body));
        f.Store.Capture(f.Write("B", Fixture.Body()));
        var rows = f.Store.List();
        Assert.Equal(2, rows.Count);
        var a = rows.Single(r => r.Profile == "profile_A");
        Assert.Equal("100", a.Run);
        Assert.Null(a.MechHp);
    }

    [Fact]
    public void Preferences_report_write_failure()
    {
        Assert.False(new UiState().Save(f.DataRoot));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Game_running_before_staging_or_commit_blocks_all_writes(int check)
    {
        var dir = f.Write("A", Fixture.Body(turn: 1));
        var step = f.Store.Capture(dir).Path!;
        f.Write("A", Fixture.Body(turn: 2));
        int calls = 0;
        var service = new RestoreService(f.Paths, f.Store, () => ++calls == check);
        Assert.Equal("E_GAME_RUNNING", Assert.Throws<RewindException>(() => service.Restore(step)).Code);
        Assert.Equal(Fixture.Body(turn: 2), File.ReadAllText(Path.Combine(dir, "saveData.lua")));
        Assert.Empty(Directory.GetFiles(dir, "*.rewind-*"));
    }

    [Fact]
    public void Close_confirmation_and_late_saves_require_separate_reviews()
    {
        var dir = f.Write("A", Fixture.Body(turn: 1));
        f.Store.Capture(dir);
        f.Write("A", Fixture.Body(turn: 2));
        var step = Assert.Single(f.Store.List());
        var review = new RestoreReview(step.FilesHash, step.Health, Assert.Single(Service.Profiles()).DiskHash);
        var running = true;
        int stopRequests = 0;
        var host = new GameHost(() => running, (_, _) => new GameInstall(), (token, _) =>
        {
            stopRequests++;
            if (token == null) throw new ClosePendingException("simulated");
            Assert.Equal("simulated", token);
            f.Write("A", Fixture.Body(turn: 3));
            running = false;
        }, (_, _) => throw new InvalidOperationException("Unexpected launch"));
        using var app = new AppSession(f.Paths, host);
        Assert.Throws<RewindException>(() => app.Restore(step.Path, step.Profile, review: review));
        Assert.Equal(0, stopRequests);
        var pending = Assert.Throws<ClosePendingException>(() => app.Restore(step.Path, step.Profile, allowClose: true, review: review));
        Assert.Equal(Fixture.Body(turn: 2), File.ReadAllText(Path.Combine(dir, "saveData.lua")));
        var changed = Assert.Throws<RewindException>(() => app.Restore(step.Path, step.Profile,
            confirmedProcess: pending.Token, allowClose: true, review: review));
        Assert.Equal("E_REVIEW_CHANGED", changed.Code);
        Assert.Equal(Fixture.Body(turn: 3), File.ReadAllText(Path.Combine(dir, "saveData.lua")));
        Assert.Empty(Service.Backups());
    }

    [Fact]
    public void Unique_steps_and_different_runs_do_not_require_board_reads()
    {
        var a = new SnapshotRow { Profile = "A", Path = "a", Slot = "same", Run = "1" };
        var b = new SnapshotRow { Profile = "A", Path = "b", Slot = "same", Run = "2" };
        int calls = 0;
        SnapshotMarks.Apply([a, b], _ => { calls++; return BoardFace.Empty; });
        Assert.Equal(0, calls);
    }
}
