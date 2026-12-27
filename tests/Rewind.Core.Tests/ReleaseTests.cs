using Rewind.Lua;
using Xunit;

namespace Rewind.Tests;

public sealed class ReleaseTests : IDisposable
{
    readonly Fixture fixture = new();

    public void Dispose() => fixture.Dispose();

    RestoreService Restore => fixture.Restore;

    [Fact]
    public void New_profile_is_captured_on_the_first_save_and_only_once()
    {
        using var session = fixture.Session();
        session.Initialize();
        fixture.Write("First", Fixture.Body());
        var saved = session.Sync();
        Assert.Equal("saved", saved.Notice);
        Assert.Equal("profile_First", Assert.Single(saved.Rows).Profile);
        Assert.True(Assert.Single(saved.Profiles).HasSave);
        var next = session.Sync();
        Assert.Empty(next.Notice);
        Assert.Single(next.Rows);
    }

    [Fact]
    public void Existing_save_can_be_kept_manually_without_replaying_history()
    {
        fixture.Write("Now", Fixture.Body());
        using var session = fixture.Session();
        session.Initialize();
        Assert.Empty(session.State.Rows);
        Assert.Equal(CaptureState.Created, session.Capture("profile_Now").State);
        Assert.Equal(CaptureState.Same, session.Capture("profile_Now").State);
        Assert.Single(session.Sync().Rows);
    }

    [Fact]
    public void Missing_save_root_keeps_archived_profiles_separate_and_recovers()
    {
        fixture.Store.Capture(fixture.Write("A", Fixture.Body()));
        fixture.Store.Capture(fixture.Write("B", Fixture.Body()));
        Directory.Move(fixture.SaveRoot, Path.Combine(fixture.Root, "away"));
        using var session = fixture.Session();
        session.Initialize();
        Assert.True(session.State.SaveRootMissing);
        Assert.Equal(2, session.State.Profiles.Count);
        Assert.All(session.State.Profiles, row => Assert.False(row.HasSave));
        fixture.Write("New", Fixture.Body(seed: 987));
        Assert.False(session.Sync().SaveRootMissing);
        Assert.Equal(3, session.State.Rows.Count);
    }

    [Fact]
    public void Failed_capture_retries_same_signature_without_hiding_other_profiles()
    {
        using var session = fixture.Session();
        session.Initialize();
        var blocked = Path.Combine(fixture.Paths.SnapshotRoot, "profile_A");
        File.WriteAllText(blocked, "blocked");
        fixture.Write("A", Fixture.Body());
        fixture.Write("B", Fixture.Body());
        var failed = session.Sync();
        Assert.Equal("error", failed.Notice);
        Assert.Equal("profile_B", Assert.Single(failed.Rows).Profile);
        File.Delete(blocked);
        Assert.Equal(2, session.Sync().Rows.Count);
        Assert.Empty(session.LastError);
    }

    [Fact]
    public void Late_frame_goes_to_latest_step_of_matching_profile_only()
    {
        var other = fixture.Store.Capture(fixture.Write("B", Fixture.Body())).Path!;
        var old = fixture.Store.Capture(fixture.Write("A", Fixture.Body(turn: 2))).Path!;
        var step = fixture.Store.Capture(fixture.Write("A", Fixture.Body(turn: 3))).Path!;
        var cache = Path.Combine(fixture.Paths.ScreenCacheRoot, "profile_A.png");
        File.WriteAllBytes(cache, Fixture.OnePixelPng);
        fixture.Store.AttachScreens("profile_A");
        Assert.Equal(Fixture.OnePixelPng, File.ReadAllBytes(Path.Combine(step, "screen.png")));
        Assert.False(File.Exists(Path.Combine(old, "screen.png")));
        Assert.False(File.Exists(Path.Combine(other, "screen.png")));
    }

    [Fact]
    public void Board_match_never_discards_changed_profile_or_undo_data()
    {
        var dir = fixture.Write("A", Fixture.Body());
        var step = fixture.Store.Capture(dir).Path!;
        File.WriteAllText(Path.Combine(dir, "profile.lua"), "later");
        File.WriteAllText(Path.Combine(dir, "undoSave.lua"), "undo");
        File.WriteAllText(Path.Combine(dir, "saveData.lua.backup"), "previous");
        Restore.Restore(step);
        var backup = Assert.Single(Directory.GetDirectories(Path.Combine(fixture.Paths.BackupRoot, "profile_A")));
        Assert.Equal("later", File.ReadAllText(Path.Combine(backup, "profile.lua")));
        Assert.Equal("undo", File.ReadAllText(Path.Combine(backup, "undoSave.lua")));
        Assert.Equal("previous", File.ReadAllText(Path.Combine(backup, "saveData.lua.backup")));
        Assert.False(File.Exists(Path.Combine(dir, "saveData.lua.backup")));
    }

    [Fact]
    public void Modified_snapshot_is_refused_even_when_size_and_timestamp_are_unchanged()
    {
        var profile = fixture.Write("A", Fixture.Body(turn: 2));
        var step = fixture.Store.Capture(profile).Path!;
        var file = Path.Combine(step, "saveData.lua");
        var time = File.GetLastWriteTimeUtc(file);
        File.WriteAllText(file, Fixture.Body(turn: 3));
        File.SetLastWriteTimeUtc(file, time);
        Assert.Equal("E_SNAPSHOT_HASH", Assert.Throws<RewindException>(() => Restore.Restore(step)).Code);
        Assert.Equal(Fixture.Body(turn: 2), File.ReadAllText(Path.Combine(profile, "saveData.lua")));
    }

    [Theory]
    [InlineData("profile_Second")]
    [InlineData("profile_X/../profile_Second")]
    [InlineData(@"profile_X\..\profile_Second")]
    public void Manifest_cannot_redirect_a_restore(string name)
    {
        var step = fixture.Store.Capture(fixture.Write("First", Fixture.Body())).Path!;
        ManifestFile.SetAssignment(Path.Combine(step, "manifest.lua"), "profile", LuaText.Quote(name));
        Assert.Equal("E_SNAPSHOT_PROFILE", Assert.Throws<RewindException>(() => Restore.Validate(step)).Code);
        Assert.False(Directory.Exists(Path.Combine(fixture.SaveRoot, "profile_Second")));
        Assert.Equal(SaveHealth.Damaged, Assert.Single(fixture.Store.List()).Health);
    }

    [Fact]
    public void Invalid_target_leaves_all_files_intact_and_cleans_up_temps()
    {
        var profile = fixture.Write("A", Fixture.Body(), "undo");
        var step = fixture.Store.Capture(profile).Path!;
        fixture.Write("A", Fixture.Body(turn: 8));
        Directory.CreateDirectory(Path.Combine(profile, "undoSave.lua"));
        Assert.Throws<IOException>(() => Restore.Restore(step));
        Assert.Equal(Fixture.Body(turn: 8), File.ReadAllText(Path.Combine(profile, "saveData.lua")));
        Assert.Empty(Directory.GetFiles(profile, "*.rewind-*"));
    }

    [Fact]
    public void Locked_profile_rolls_back_a_save_already_replaced_on_Windows()
    {
        if (!OperatingSystem.IsWindows()) return;
        var dir = fixture.Write("Rollback", Fixture.Body(turn: 2));
        var step = fixture.Store.Capture(dir).Path!;
        var later = Fixture.Body(turn: 7);
        fixture.Write("Rollback", later);
        // Allow staging and backup to read this second file, but deny its replacement.
        using var held = File.Open(Path.Combine(dir, "profile.lua"), FileMode.Open, FileAccess.Read, FileShare.Read);
        var failure = Record.Exception(() => Restore.Restore(step));
        Assert.True(failure is IOException or UnauthorizedAccessException);
        Assert.Equal(later, File.ReadAllText(Path.Combine(dir, "saveData.lua")));
        Assert.Empty(Directory.GetFiles(dir, "*.rewind-*"));
        Assert.Single(Directory.GetDirectories(Path.Combine(fixture.Paths.BackupRoot, "profile_Rollback")));
    }

    [Fact]
    public void Invalid_settings_backup_never_partially_changes_settings()
    {
        var path = Path.Combine(fixture.SaveRoot, "settings.lua");
        const string original = "Settings = { [\"last_profile\"] = \"First\", }";
        File.WriteAllText(path, original);
        File.WriteAllText(path + ".backup", "bad");
        Assert.Throws<RewindException>(() => Restore.SetLastProfile("profile_Second"));
        Assert.Equal(original, File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(fixture.SaveRoot, "*.rewind-*"));
    }

    [Fact]
    public void Bracket_manifest_preserves_custom_lines_and_literal_escapes()
    {
        var dir = fixture.Store.Capture(fixture.Write("Legacy", Fixture.Body())).Path!;
        var file = Path.Combine(dir, "manifest.lua");
        File.WriteAllText(file, """
            manifest = {
              ["profile"] = "profile_Legacy",
              ["note"] = "before", -- untouched
              ["network_max"] = 7,
              ["protect"] = false,
              ["custom"] = "future",
            }
            """);
        const string note = "C:\\new\\run \"1\" 🐝";
        fixture.Store.SetNote(dir, note);
        fixture.Store.SetProtected(dir, true);
        var fields = ManifestFile.Read(file);
        Assert.Equal(note, fields.Note);
        Assert.True(fields.Protect);
        Assert.Equal(7, fields.NetworkMax);
        Assert.Equal("profile_Legacy", Restore.Validate(dir));
        Assert.Contains("-- untouched", File.ReadAllText(file));
        Assert.Contains("[\"custom\"] = \"future\"", File.ReadAllText(file));
        fixture.Store.SetNote(dir, new string('a', 199) + "🐝");
        Assert.Equal(new string('a', 199), ManifestFile.Read(file).Note);
    }

    [Theory]
    [InlineData("profile.lua")]
    [InlineData("undoSave.lua")]
    public void Missing_companion_is_detected_and_a_fresh_save_can_replace_it(string filename)
    {
        var dir = fixture.Write("A", Fixture.Body(), "undo");
        var step = fixture.Store.Capture(dir).Path!;
        File.Delete(Path.Combine(step, filename));
        Assert.Equal("E_SNAPSHOT_HASH", Assert.Throws<RewindException>(() => Restore.Validate(step)).Code);
        var retry = fixture.Store.Capture(dir);
        Assert.Equal(CaptureState.Created, retry.State);
        Assert.Equal("profile_A", Restore.Validate(retry.Path!));
    }

    [Fact]
    public void Queued_save_is_not_lost_on_a_temporary_failure()
    {
        var path = Path.Combine(fixture.Paths.IncomingRoot, "copy.lua");
        File.WriteAllText(path, Fixture.Body());
        File.WriteAllText(path + ".profile", "profile_Late");
        Assert.Empty(fixture.Store.ReceiveIncoming(fixture.Paths.IncomingRoot));
        Assert.True(File.Exists(path));
        fixture.Profile("Late");
        Assert.Single(fixture.Store.ReceiveIncoming(fixture.Paths.IncomingRoot));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void An_unrelated_file_or_bundle_cannot_be_remembered_as_the_game()
    {
        var path = Path.Combine(fixture.Root, "BreachHelper.exe");
        File.WriteAllText(path, "");
        Directory.CreateDirectory(Path.Combine(fixture.Root, "Other.app"));
        Assert.Null(GameService.From(path));
        Assert.Null(GameService.From(fixture.Root));
        Assert.False(GameService.IsGameName("BreachHelper"));
        Assert.True(GameService.IsGameName("Breach"));
    }
}
