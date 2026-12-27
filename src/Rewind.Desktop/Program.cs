using System.Security.Cryptography;
using System.Text;
using Avalonia;
using Rewind.Desktop.Platform;

namespace Rewind.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0) return Cli.Run(args);

        ConsoleWindow.Detach();
        return RunWindow(args);
    }

    static int RunWindow(string[] args)
    {
        Options options;
        try
        {
            options = Options.Parse(args);
        }
        catch (RewindException)
        {
            options = new Options { Command = "" };
        }

        RewindPaths paths;
        try
        {
            paths = RewindPaths.Create(options.SaveDir, options.DataDir);
            paths.EnsureDirectories();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Cannot use the data folder: " + ex.Message);
            return 1;
        }

        using var mutex = new Mutex(true, MutexName(paths.DataRoot), out var first);
        if (!first)
        {
            try
            {
                File.WriteAllText(paths.ShowRequestPath, DateTime.Now.ToString("O"));
            }
            catch (IOException)
            {
                // The other copy is already closing; nothing to do.
            }
            return 0;
        }

        BuildAvaloniaApp(options).StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp(Options options) =>
        AppBuilder.Configure(() => new App(options))
            .UsePlatformDetect()
            .LogToTrace();

    internal static string MutexName(string dataRoot)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(dataRoot.ToLowerInvariant()));
        return "ITB-Rewind-" + Convert.ToHexString(bytes, 0, 8);
    }
}
