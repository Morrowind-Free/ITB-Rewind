using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace Rewind.Desktop;

public sealed class App : Application
{
    readonly Options options;

    public App(Options options)
    {
        this.options = options;
    }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var paths = RewindPaths.Create(options.SaveDir, options.DataDir);
            paths.EnsureDirectories();
            Log.Open(paths.DataRoot);

            if (options.Game != null) GameService.RememberRoot(paths, options.Game);

            var session = new AppSession(paths);
            try
            {
                session.Initialize();
            }
            catch (Exception ex)
            {
                Log.Error("Could not read the save folder: " + ex, "start");
            }

            desktop.MainWindow = new MainWindow(session);
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
