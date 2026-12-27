using Xunit;

namespace Rewind.Tests;

/// <summary>A folder named on the command line is checked, not guessed at.</summary>
public sealed class GameServiceTests : IDisposable
{
    readonly Fixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    string Folder => Path.Combine(_fixture.Root, "given");

    [Fact]
    public void An_empty_folder_is_refused()
    {
        Directory.CreateDirectory(Folder);

        var error = Assert.Throws<RewindException>(() => GameService.Require(Folder));

        Assert.Equal("E_GAME_MISSING", error.Code);
    }

    [Fact]
    public void A_path_that_does_not_exist_is_refused()
    {
        var error = Assert.Throws<RewindException>(() => GameService.Require(Path.Combine(Folder, "nothing")));

        Assert.Equal("E_GAME_MISSING", error.Code);
    }

    [Fact]
    public void A_file_path_stands_for_the_folder_that_holds_it()
    {
        Directory.CreateDirectory(Folder);
        var target = Path.Combine(Folder, "Breach");
        File.WriteAllText(target, "");

        var install = GameService.Require(target);

        Assert.Equal(Folder, install.Root);
        Assert.Equal(target, install.Target);
    }

    [Fact]
    public void From_keeps_the_folder_and_the_executable_apart()
    {
        Directory.CreateDirectory(Folder);
        var target = Path.Combine(Folder, "IntoTheBreach");
        File.WriteAllText(target, "");

        var install = GameService.From(target);

        Assert.NotNull(install);
        Assert.Equal(Folder, install!.Root);
        Assert.Equal(target, install.Target);
        Assert.False(install.IsBundle);
    }

    [Fact]
    public void A_blank_path_is_not_a_game()
    {
        Assert.Null(GameService.From(""));
        Assert.Null(GameService.From("   "));
    }
}
