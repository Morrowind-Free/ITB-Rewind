using Xunit;

namespace Rewind.Tests;

public sealed class UiStateTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), "rewind-ui-" + Guid.NewGuid().ToString("N"));

    public UiStateTests() => Directory.CreateDirectory(folder);

    string Write(string body)
    {
        var path = Path.Combine(folder, "window-ui.txt");
        System.IO.File.WriteAllText(path, body);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void Starts_light_and_keeps_the_chosen_theme()
    {
        Assert.False(UiState.Load(Path.Combine(folder, "window-ui.txt")).Dark);
        Assert.False(UiState.Load(Path.Combine(folder, "window-ui.txt")).Screenshots);

        var path = Path.Combine(folder, "window-ui.txt");
        var state = new UiState { Dark = true, Screenshots = true, Opacity = 0.8, Scale = 1.1 };
        state.Save(path);

        var again = UiState.Load(path);
        Assert.True(again.Dark);
        Assert.True(again.Screenshots);
        Assert.Equal(0.8, again.Opacity, 3);
        Assert.Equal(1.1, again.Scale, 3);
    }

    [Fact]
    public void Reads_a_file_from_before_the_theme_existed()
    {
        var state = UiState.Load(Write("x=10\ny=20\nalpha=90\nfont=95\n"));

        Assert.False(state.Dark);
        Assert.Equal(10, state.X);
        Assert.Equal(20, state.Y);
        Assert.Equal(0.9, state.Opacity, 3);
    }

    [Fact]
    public void Falls_back_to_light_when_the_theme_is_unknown()
    {
        var state = UiState.Load(Write("theme=sepia\n"));

        Assert.False(state.Dark);
    }

    [Fact]
    public void Keeps_the_position_and_the_fraction_of_the_screen()
    {
        var path = Path.Combine(folder, "window-ui.txt");
        new UiState { X = 40, Y = 60, RelativeX = 0.25, RelativeY = 0.5, Dark = false }.Save(path);

        var state = UiState.Load(path);
        Assert.Equal(40, state.X);
        Assert.Equal(60, state.Y);
        Assert.Equal(0.25, state.RelativeX, 3);
        Assert.Equal(0.5, state.RelativeY, 3);
    }
}
