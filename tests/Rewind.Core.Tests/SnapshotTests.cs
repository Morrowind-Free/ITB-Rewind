using System.Globalization;
using Rewind.Lua;
using Xunit;

namespace Rewind.Tests;

public sealed class SnapshotTests
{
    [Fact]
    public void Keeps_the_save_and_writes_a_manifest()
    {
        using var fixture = new Fixture();
        var profile = fixture.Write("Fake", Fixture.Body(), "undo = { [\"marker\"] = 1, }");

        var result = fixture.Store.Capture(profile);
        Assert.Equal(CaptureState.Created, result.State);
        Assert.NotNull(result.Path);

        foreach (var name in new[] { "saveData.lua", "profile.lua", "undoSave.lua", "manifest.lua" })
            Assert.True(File.Exists(Path.Combine(result.Path!, name)), name);

        var fields = ManifestFile.Read(Path.Combine(result.Path!, "manifest.lua"));
        Assert.Equal("profile_Fake", fields.Profile);
        Assert.Equal("turn_start", fields.Kind);
        Assert.Equal(3, fields.Turn);
        Assert.Equal("第 1 岛 · Accord Repository · 第 3 回合开始 · 电网 5/7", fields.Label);
        Assert.Equal("", fields.Note);

        var again = fixture.Store.Capture(profile);
        Assert.Equal(CaptureState.Same, again.State);
        Assert.Equal(result.Path, again.Path);
    }

    [Fact]
    public void Notes_survive_quotes_and_stop_at_two_hundred_characters()
    {
        using var fixture = new Fixture();
        var result = fixture.Store.Capture(fixture.Write("Note", Fixture.Body()));
        var manifest = Path.Combine(result.Path!, "manifest.lua");

        const string odd = "cost $1 and $& and \"quote\" and \\slash";
        fixture.Store.SetNote(result.Path!, odd);
        Assert.Equal(odd, ManifestFile.Read(manifest).Note);

        fixture.Store.SetNote(result.Path!, new string('x', 260));
        Assert.Equal(200, ManifestFile.Read(manifest).Note.Length);
    }

    [Fact]
    public void Different_tactical_attempts_are_never_pruned_by_stats()
    {
        using var fixture = new Fixture();
        var firstStep = fixture.Store.Capture(fixture.Write("Dom",
            Fixture.Body(network: 2, damage: 3, mech: 1, enemy: 9, seed: 7))).Path!;
        var better = fixture.Store.Capture(fixture.Write("Dom",
            Fixture.Body(network: 6, mech: 5, enemy: 1, seed: 7))).Path!;

        var rows = fixture.Store.List();
        Assert.Equal("keep", rows.Single(row => row.Path == firstStep).Group);
        Assert.Empty(rows.Single(row => row.Path == firstStep).RecycleReason);
        Assert.Equal("keep", rows.Single(row => row.Path == better).Group);

        var oldBest = fixture.Store.Capture(fixture.Write("Latest",
            Fixture.Body(network: 6, mech: 5, enemy: 1, seed: 8))).Path!;
        var secondStep = fixture.Store.Capture(fixture.Write("Latest",
            Fixture.Body(network: 2, damage: 3, mech: 1, enemy: 9, seed: 8))).Path!;

        var latest = fixture.Store.List().Where(row => row.Profile == "profile_Latest").ToList();
        Assert.Equal("keep", latest.Single(row => row.Path == oldBest).Group);
        Assert.Equal("keep", latest.Single(row => row.Path == secondStep).Group);
    }

    [Fact]
    public void A_note_keeps_an_attempt_from_being_recycled()
    {
        using var fixture = new Fixture();
        var pinned = fixture.Store.Capture(fixture.Write("Pin",
            Fixture.Body(network: 2, damage: 3, mech: 1, enemy: 9, seed: 9))).Path!;
        fixture.Store.SetNote(pinned, "keep this branch");

        fixture.Store.Capture(fixture.Write("Pin",
            Fixture.Body(network: 6, mech: 5, enemy: 1, seed: 9)));

        Assert.Equal("keep", fixture.Store.List().Single(row => row.Path == pinned).Group);
    }

    [Fact]
    public void Capturing_an_expired_position_revives_it()
    {
        using var fixture = new Fixture();
        var body = Fixture.Body(network: 2, damage: 3, mech: 1, enemy: 9, seed: 11);
        var first = fixture.Store.Capture(fixture.Write("Revive", body)).Path!;
        ManifestFile.SetPlacement(first, "recycle", "age", false);

        fixture.Store.Capture(fixture.Write("Revive", Fixture.Body(network: 6, mech: 5, enemy: 1, seed: 11)));
        var again = fixture.Store.Capture(fixture.Write("Revive", body));

        Assert.Equal(CaptureState.Revived, again.State);
        Assert.Equal(first, again.Path);
        Assert.Equal("keep", fixture.Store.List().Single(row => row.Path == first).Group);
    }

    [Fact]
    public void Retention_never_empties_the_trash()
    {
        using var fixture = new Fixture();
        var expired = fixture.Store.Capture(fixture.Write("Expire",
            Fixture.Body(network: 2, damage: 3, mech: 1, enemy: 9, seed: 10))).Path!;
        fixture.Store.Capture(fixture.Write("Expire",
            Fixture.Body(network: 6, mech: 5, enemy: 1, seed: 10)));

        ManifestFile.SetPlacement(expired, "recycle", "age", false);
        fixture.Store.Retention(30);
        Assert.True(Directory.Exists(expired));
        fixture.Store.Recover(expired);
        Assert.False(fixture.Store.List().Single(row => row.Path == expired).IsRecycled);
    }

    [Fact]
    public void Retention_recycles_expired_automatic_steps_but_keeps_notes()
    {
        using var fixture = new Fixture();
        var kept = fixture.Store.Capture(fixture.Write("Restore", Fixture.Body())).Path!;

        var copy = Path.Combine(Path.GetDirectoryName(kept)!, "20000101-000000");
        CopyDirectory(kept, copy);
        fixture.Write("Restore", Fixture.Body(turn: 4));
        ManifestFile.SetAssignment(Path.Combine(copy, "manifest.lua"), "captured_at", "\"2000-01-01T00:00:00.000\"");
        fixture.Store.Retention(30);
        Assert.True(fixture.Store.List().Single(row => row.Path == copy).IsRecycled);

        var noted = Path.Combine(Path.GetDirectoryName(kept)!, "20000102-000000");
        CopyDirectory(kept, noted);
        ManifestFile.SetAssignment(Path.Combine(noted, "manifest.lua"), "captured_at", "\"2000-01-02T00:00:00.000\"");
        ManifestFile.SetNote(noted, "keep");
        fixture.Store.Retention(30);
        Assert.False(fixture.Store.List().Single(row => row.Path == noted).IsRecycled);
    }

    [Fact]
    public void Deletes_only_inside_the_snapshot_folder()
    {
        using var fixture = new Fixture();
        var error = Assert.Throws<RewindException>(() => fixture.Store.RemoveSnapshot(fixture.SaveRoot));
        Assert.Equal("E_SNAPSHOT_PATH", error.Code);

        var kept = fixture.Store.Capture(fixture.Write("Gone", Fixture.Body())).Path!;
        Assert.Throws<RewindException>(() => fixture.Store.RemoveSnapshot(kept));
        fixture.Store.Trash(kept);
        fixture.Store.RemoveSnapshot(kept);
        Assert.False(Directory.Exists(kept));
    }

    [Fact]
    public void A_fresh_picture_is_attached_and_a_stale_one_is_not()
    {
        using var fixture = new Fixture();
        var cache = Path.Combine(fixture.DataRoot, "screen-cache", "profile_Pic.png");
        Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
        File.WriteAllBytes(cache, Fixture.OnePixelPng);

        var first = fixture.Store.Capture(fixture.Write("Pic", Fixture.Body(seed: 42, turn: 1))).Path!;
        Assert.True(File.Exists(Path.Combine(first, "screen.png")));

        File.SetLastWriteTimeUtc(cache, DateTime.UtcNow.AddMinutes(-5));
        var second = fixture.Store.Capture(fixture.Write("Pic", Fixture.Body(seed: 42, turn: 2))).Path!;
        Assert.False(File.Exists(Path.Combine(second, "screen.png")));
    }

    [Fact]
    public void Two_profiles_with_the_same_visible_name_are_told_apart()
    {
        using var fixture = new Fixture();
        fixture.Profile("Same");
        fixture.Profile("Same2");
        File.WriteAllText(Path.Combine(fixture.SaveRoot, "profile_Same2", "profile.lua"),
            "profile = { [\"visible_name\"] = \"Same\", }");

        var profiles = fixture.Restore.Profiles();
        Assert.Equal(2, profiles.Count(item => item.Name.StartsWith("profile_Same", StringComparison.Ordinal)));
    }

    [Fact]
    public void Keeps_at_most_five_restore_backups_per_profile()
    {
        using var fixture = new Fixture();
        var profile = fixture.Write("Cap", Fixture.Body());
        var restore = fixture.Restore;
        var backupRoot = Path.Combine(fixture.Paths.BackupRoot, "profile_Cap");
        var unmanaged = Directory.CreateDirectory(Path.Combine(backupRoot, "20000101-000000-0000000"));
        File.WriteAllText(Path.Combine(unmanaged.FullName, "saveData.lua"), "unmanaged");
        restore.BackupProfileFiles(profile);
        var first = restore.LastBackup!;
        for (var n = 0; n < RewindInfo.BackupKeep; n++)
            restore.BackupProfileFiles(profile);

        restore.RemoveExtraBackups();
        Assert.False(Directory.Exists(first));
        Assert.True(Directory.Exists(unmanaged.FullName));
        Assert.Equal(RewindInfo.BackupKeep, Directory.GetFiles(backupRoot, "rewind.sha256", SearchOption.AllDirectories).Length);
    }

    static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
    }
}

public sealed class RestoreTests
{
    [Fact]
    public void Writes_the_saved_files_back_and_keeps_a_copy_of_what_was_there()
    {
        using var fixture = new Fixture();
        var profile = fixture.Write("Restore", Fixture.Body(), "undo = { [\"marker\"] = 1, }");
        var snapshot = fixture.Store.Capture(profile).Path!;
        var original = File.ReadAllText(Path.Combine(profile, "saveData.lua"));
        File.WriteAllText(Path.Combine(profile, "saveData.lua"), "changed");

        var written = fixture.Restore.Restore(snapshot);

        Assert.Equal(profile, written);
        Assert.Equal(original, File.ReadAllText(Path.Combine(profile, "saveData.lua")));

        var backups = Directory.GetDirectories(Path.Combine(fixture.Paths.BackupRoot, "profile_Restore"));
        Assert.Single(backups);
        Assert.True(File.Exists(Path.Combine(backups[0], "saveData.lua")));
    }

    [Fact]
    public void Deletes_an_undo_buffer_that_belongs_to_a_later_position()
    {
        using var fixture = new Fixture();
        var profile = fixture.Write("NoUndo", Fixture.Body(seed: 21));
        var snapshot = fixture.Store.Capture(profile).Path!;
        File.WriteAllText(Path.Combine(profile, "undoSave.lua"), "stale = true");

        fixture.Restore.Restore(snapshot);
        Assert.False(File.Exists(Path.Combine(profile, "undoSave.lua")));
    }

    [Fact]
    public void Refuses_a_snapshot_without_its_save()
    {
        using var fixture = new Fixture();
        var broken = Path.Combine(fixture.Paths.SnapshotRoot, "profile_Broken", "20000101-000000");
        Directory.CreateDirectory(broken);
        File.WriteAllText(Path.Combine(broken, "manifest.lua"), "return { profile = \"profile_Broken\", }");

        var error = Assert.Throws<RewindException>(() => fixture.Restore.Restore(broken));
        Assert.Equal("E_SNAPSHOT_INCOMPLETE", error.Code);
    }

    [Fact]
    public void Remembers_the_last_profile_without_touching_other_settings()
    {
        using var fixture = new Fixture();
        var settings = "Settings = {\n[\"debug\"] = 0,\n[\"language\"] = 2,\n[\"last_profile\"] = \"AI\",\n}\n";
        File.WriteAllText(Path.Combine(fixture.SaveRoot, "settings.lua"), settings);
        File.WriteAllText(Path.Combine(fixture.SaveRoot, "settings.lua.backup"), settings);

        var service = fixture.Restore;
        service.SetLastProfile("profile_Fake");

        Assert.Equal("Fake", service.LastProfile());
        Assert.Contains("[\"debug\"] = 0", File.ReadAllText(Path.Combine(fixture.SaveRoot, "settings.lua")));
        Assert.Contains("[\"last_profile\"] = \"Fake\"",
            File.ReadAllText(Path.Combine(fixture.SaveRoot, "settings.lua.backup")));
    }

    [Fact]
    public void Refuses_to_write_settings_when_the_file_is_missing()
    {
        using var fixture = new Fixture();
        var service = fixture.Restore;
        var error = Assert.Throws<RewindException>(() => service.SetLastProfile("profile_Fake"));
        Assert.Equal("E_SETTINGS", error.Code);
    }
}

public sealed class StringsTests
{
    [Fact]
    public void Every_bundled_text_is_present_for_every_language()
    {
        Assert.True(Strings.SelfTest());
    }

    [Fact]
    public void Falls_back_to_english_for_an_unknown_language()
    {
        Assert.Equal(Strings.T("en", "history"), Strings.T("xx", "history"));
    }

    [Fact]
    public void Traditional_chinese_has_its_own_wording()
    {
        foreach (var key in new[] { "install", "uninstall", "save_missing", "game_folder", "theme_light" })
        {
            Assert.NotEqual(Strings.T("en", key), Strings.T("zh-TW", key));
            Assert.NotEqual(Strings.T("zh", key), Strings.T("zh-TW", key));
        }
    }
}
