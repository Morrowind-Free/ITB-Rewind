using Xunit;

namespace Rewind.Tests;

/// <summary>Putting the Lua entry into a game folder and taking it out again.</summary>
public sealed class InstallServiceTests : IDisposable
{
    const string OtherEntry = "-- another loader\n";

    readonly Fixture _fixture = new();

    public InstallServiceTests()
    {
        GameRoot = Path.Combine(_fixture.Root, "game");
        Scripts = Path.Combine(GameRoot, "scripts");
        Directory.CreateDirectory(Scripts);
    }

    public void Dispose() => _fixture.Dispose();

    string GameRoot { get; }

    string Scripts { get; }

    string Loader => Path.Combine(Scripts, "modloader.lua");

    string Mods => Path.Combine(GameRoot, "mods", RewindInfo.ModId);

    string Installed(string relative) => Path.Combine(Mods, relative);

    GameInstall Game() => new() { Root = GameRoot, Target = Path.Combine(GameRoot, "Breach.exe") };

    static void Write(string path, string text)
    {
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        File.WriteAllText(path, text);
    }

    [Fact]
    public void A_copy_without_scripts_gets_nothing()
    {
        var result = InstallService.Install(_fixture.Paths, Game());

        Assert.Equal("no_scripts", result.Code);
        Assert.False(result.ScriptsFound);
        Assert.False(Directory.Exists(Mods));
    }

    [Fact]
    public void The_entry_and_the_payload_land_in_the_game()
    {
        Write(Loader, "");

        var result = InstallService.Install(_fixture.Paths, Game());

        Assert.Equal("installed", result.Code);
        Assert.True(result.ScriptsFound);
        Assert.False(result.LoaderDetected);
        Assert.Equal(ModPayload.InitLua, File.ReadAllText(Installed(Path.Combine("scripts", "init.lua"))));
        Assert.Equal(ModPayload.LogLua, File.ReadAllText(Installed(Path.Combine("game", "log.lua"))));
        Assert.Equal(RewindInfo.Version + "\n", File.ReadAllText(Installed("VERSION")));
        Assert.Contains(ModPayload.EntryMark, File.ReadAllText(Loader));
    }

    [Fact]
    public void Someone_elses_entry_is_left_alone()
    {
        Write(Loader, OtherEntry);

        var result = InstallService.Install(_fixture.Paths, Game());

        Assert.Equal("conflict", result.Code);
        Assert.True(result.ScriptsFound);
        Assert.Equal(OtherEntry, File.ReadAllText(Loader));
        Assert.False(Directory.Exists(Mods));
    }

    [Fact]
    public void Force_keeps_the_other_entry_beside_it()
    {
        Write(Loader, OtherEntry);

        var result = InstallService.Install(_fixture.Paths, Game(), force: true);

        Assert.Equal("installed", result.Code);
        Assert.Equal(OtherEntry, File.ReadAllText(Loader + ".rewind-backup"));
        Assert.Contains(ModPayload.EntryMark, File.ReadAllText(Loader));
    }

    [Fact]
    public void Uninstall_puts_the_other_entry_back()
    {
        Write(Loader, OtherEntry);
        InstallService.Install(_fixture.Paths, Game(), force: true);

        var result = InstallService.Uninstall(_fixture.Paths, Game());

        Assert.Equal("removed", result.Code);
        Assert.Equal(OtherEntry, File.ReadAllText(Loader));
        Assert.False(File.Exists(Loader + ".rewind-backup"));
        Assert.False(Directory.Exists(Mods));
    }

    [Fact]
    public void Uninstall_clears_the_stub_it_wrote()
    {
        Write(Loader, "");
        InstallService.Install(_fixture.Paths, Game());

        var result = InstallService.Uninstall(_fixture.Paths, Game());

        Assert.Equal("removed", result.Code);
        Assert.Equal("", File.ReadAllText(Loader));
        Assert.False(Directory.Exists(Mods));
    }

    [Fact]
    public void Uninstall_leaves_a_loader_that_gained_other_content()
    {
        Write(Loader, "");
        InstallService.Install(_fixture.Paths, Game());
        File.AppendAllText(Loader, "\n-- added later\n");

        var result = InstallService.Uninstall(_fixture.Paths, Game());

        Assert.Equal("removed", result.Code);
        Assert.False(Directory.Exists(Mods));
        var text = File.ReadAllText(Loader);
        Assert.Contains(ModPayload.EntryMark, text);
        Assert.Contains("-- added later", text);
    }

    [Fact]
    public void A_real_mod_loader_keeps_its_own_entry()
    {
        Write(Path.Combine(Scripts, "mod_loader", "mod_loader.lua"), "-- loader\n");
        Write(Loader, "-- loader entry\n");

        var result = InstallService.Install(_fixture.Paths, Game());

        Assert.Equal("installed", result.Code);
        Assert.True(result.LoaderDetected);
        Assert.Equal("-- loader entry\n", File.ReadAllText(Loader));
        Assert.True(File.Exists(Installed(Path.Combine("scripts", "init.lua"))));
    }

    [Fact]
    public void Installing_twice_changes_nothing_visible()
    {
        Write(Loader, "");
        InstallService.Install(_fixture.Paths, Game());
        var first = File.ReadAllText(Loader);

        var again = InstallService.Install(_fixture.Paths, Game());

        Assert.Equal("installed", again.Code);
        Assert.Equal(first, File.ReadAllText(Loader));
        Assert.False(File.Exists(Loader + ".rewind-backup"));
    }

    [Fact]
    public void Uninstall_keeps_extra_files_and_modified_loader_even_with_a_backup()
    {
        Write(Loader, OtherEntry);
        InstallService.Install(_fixture.Paths, Game(), force: true);
        Write(Installed("notes.txt"), "keep");
        File.AppendAllText(Loader, "\n-- changed");
        Assert.Equal("conflict", InstallService.Install(_fixture.Paths, Game()).Code);
        InstallService.Uninstall(_fixture.Paths, Game());
        Assert.Equal("keep", File.ReadAllText(Installed("notes.txt")));
        Assert.Contains("-- changed", File.ReadAllText(Loader));
        Assert.Equal(OtherEntry, File.ReadAllText(Loader + ".rewind-backup"));
    }

    [Theory]
    [InlineData("scripts/init.lua")]
    [InlineData("game/log.lua")]
    [InlineData("VERSION")]
    public void Reinstall_even_with_force_preserves_local_mod_edits(string file)
    {
        Write(Loader, "");
        InstallService.Install(_fixture.Paths, Game());
        Write(Installed(file), "custom content");
        var entry = File.ReadAllBytes(Loader);
        Assert.Equal("conflict", InstallService.Install(_fixture.Paths, Game(), force: true).Code);
        Assert.Equal("custom content", File.ReadAllText(Installed(file)));
        Assert.Equal(entry, File.ReadAllBytes(Loader));
    }

    [Fact]
    public void Bundle_installation_never_writes_to_sibling_scripts()
    {
        Write(Loader, OtherEntry);
        var app = Path.Combine(GameRoot, "Breach.app");
        var loader = Path.Combine(app, "Contents", "Resources", "scripts", "modloader.lua");
        Write(loader, "");
        var game = new GameInstall { IsBundle = true, Root = GameRoot, Target = app };
        Assert.Equal("installed", InstallService.Install(_fixture.Paths, game).Code);
        Assert.Equal(app, GameService.ReadNote(_fixture.Paths));
        Assert.Equal(OtherEntry, File.ReadAllText(Loader));
        Assert.Contains(ModPayload.EntryMark, File.ReadAllText(loader));
    }

    [Fact]
    public void The_game_folder_is_remembered()
    {
        Write(Loader, "");

        InstallService.Install(_fixture.Paths, Game());

        Assert.Equal(GameRoot, GameService.ReadNote(_fixture.Paths));
    }
}
