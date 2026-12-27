using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Rewind;

/// <summary>A detected copy of the game.</summary>
public sealed class GameInstall
{
    /// <summary>The folder that holds <c>mods/</c> and <c>scripts/</c> (inside the bundle on macOS).</summary>
    public string Root = "";

    /// <summary>The executable, or the <c>.app</c> bundle on macOS.</summary>
    public string Target = "";

    public bool IsBundle;

    public string Label => Path.GetFileName(Root.TrimEnd(Path.DirectorySeparatorChar)) is { Length: > 0 } name
        ? name
        : Root;
}

/// <summary>Finding, starting and stopping the game on Windows, macOS and Linux.</summary>
public static class GameService
{
    static readonly string[] ProcessNames =
    {
        "Breach", "Into the Breach", "IntoTheBreach",
        "Breach.x86_64", "Into the Breach.x86_64", "IntoTheBreach.x86_64",
        "Breach.x86",
    };

    static readonly string[] FolderNames = { "Into the Breach", "IntoTheBreach" };

    public static bool IsRunning()
    {
        var processes = Running();
        foreach (var process in processes) process.Dispose();
        return processes.Count > 0;
    }

    public static List<Process> Running()
    {
        var found = new List<Process>();
        foreach (var process in Process.GetProcesses())
        {
            if (LooksLikeGame(process)) found.Add(process);
            else process.Dispose();
        }
        return found;
    }

    static bool LooksLikeGame(Process process)
    {
        string name;
        try
        {
            name = process.ProcessName;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }

        if (IsGameName(name)) return true;
        // Linux may report only the first 15 bytes of the executable name.
        if (!OperatingSystem.IsLinux() || name.Length != 15 ||
            !ProcessNames.Any(candidate => candidate.StartsWith(name, StringComparison.OrdinalIgnoreCase))) return false;
        var path = ExecutablePath(process);
        return path != null && IsGameName(Path.GetFileName(path));
    }

    public static bool IsGameName(string name) =>
        ProcessNames.Contains(name, StringComparer.OrdinalIgnoreCase);

    static bool IsBundleName(string path) =>
        path.EndsWith(".app", StringComparison.OrdinalIgnoreCase)
        && IsGameName(Path.GetFileNameWithoutExtension(path));

    public static GameInstall? Find(RewindPaths paths, string? hint = null)
    {
        var seen = new HashSet<string>(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(hint))
        {
            var given = hint!.Trim().Trim('"');
            return From(given);
        }

        var environment = Environment.GetEnvironmentVariable("ITB_GAME_DIR");
        if (!string.IsNullOrWhiteSpace(environment))
        {
            return From(environment!);
        }

        var note = ReadNote(paths);
        if (note != null)
        {
            var install = From(note);
            if (install != null) return install;
        }

        var processes = Running();
        try
        {
            foreach (var process in processes)
            {
                var path = ExecutablePath(process);
                if (path == null) continue;
                var install = From(path);
                if (install != null) return install;
            }
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }

        foreach (var directory in CandidateDirectories())
        {
            if (!seen.Add(directory)) continue;
            var install = From(directory);
            if (install != null) return install;
        }

        return null;
    }

    /// <summary>
    /// The folder named on the command line. Unlike <see cref="Find"/>, a folder that cannot be
    /// recognised is an error: guessing would make the caller read or write a different copy of
    /// the game than the one that was asked for.
    /// </summary>
    public static GameInstall Require(string path)
    {
        return From(path) ?? throw new RewindException("E_GAME_MISSING",
            "--game does not point at an Into the Breach folder: " + path);
    }

    public static GameInstall? From(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        path = path.Trim().Trim('"');
        if (!File.Exists(path) && !Directory.Exists(path)) return null;

        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (Directory.Exists(path))
        {
            if (IsBundleName(path))
            {
                var bundleRoot = Path.GetDirectoryName(path.TrimEnd(Path.DirectorySeparatorChar));
                return new GameInstall
                {
                    Root = bundleRoot ?? path,
                    Target = path.TrimEnd(Path.DirectorySeparatorChar),
                    IsBundle = true,
                };
            }

            // A folder was given: it may be the game root, the .app, or the macOS contents folder.
            var direct = ExecutableIn(path);
            if (direct != null) return direct;

            foreach (var app in SafeDirectories(path, "*.app").Where(dir => IsBundleName(dir.Name)))
            {
                var bundleRoot = Path.GetDirectoryName(app.FullName.TrimEnd(Path.DirectorySeparatorChar));
                return new GameInstall
                {
                    Root = bundleRoot ?? path,
                    Target = app.FullName,
                    IsBundle = true,
                };
            }
            return null;
        }

        if (OperatingSystem.IsMacOS())
        {
            var current = new FileInfo(path);
            var walk = current.Directory;
            for (var depth = 0; depth < 6 && walk != null; depth++)
            {
                if (IsBundleName(walk.Name))
                {
                    return new GameInstall
                    {
                        Root = walk.Parent?.FullName ?? walk.FullName,
                        Target = walk.FullName,
                        IsBundle = true,
                    };
                }
                walk = walk.Parent;
            }
        }

        var fileName = Path.GetFileName(path);
        if (fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) fileName = fileName[..^4];
        if (!IsGameName(fileName)) return null;
        var root = Path.GetDirectoryName(path);
        return root == null ? null : new GameInstall { Root = root, Target = path };
    }

    static GameInstall? ExecutableIn(string directory)
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var name in new[] { "Breach.exe", "IntoTheBreach.exe" })
            {
                var path = Path.Combine(directory, name);
                if (File.Exists(path)) return new GameInstall { Root = directory, Target = path };
            }
            return null;
        }

        if (OperatingSystem.IsMacOS())
        {
            foreach (var app in SafeDirectories(directory, "*.app").Where(dir => IsBundleName(dir.Name)))
            {
                var bundleRoot = Path.GetDirectoryName(app.FullName.TrimEnd(Path.DirectorySeparatorChar));
                return new GameInstall
                {
                    Root = bundleRoot ?? directory,
                    Target = app.FullName,
                    IsBundle = true,
                };
            }
            var nested = Path.Combine(directory, "Contents", "MacOS");
            if (Directory.Exists(nested))
            {
                var exe = SafeFiles(nested, "*").FirstOrDefault(file => IsGameName(file.Name) && IsExecutable(file.FullName));
                if (exe != null)
                {
                    var bundleRoot = Path.GetFullPath(Path.Combine(directory, "..", ".."));
                    return new GameInstall { Root = bundleRoot, Target = exe.FullName };
                }
            }
            return null;
        }

        foreach (var name in new[] { "Breach.x86_64", "Into the Breach.x86_64", "IntoTheBreach.x86_64", "Breach", "Breach.x86" })
        {
            var path = Path.Combine(directory, name);
            if (File.Exists(path) && IsExecutable(path)) return new GameInstall { Root = directory, Target = path };
        }
        foreach (var file in SafeFiles(directory, "*"))
        {
            var name = Path.GetFileName(file.FullName);
            if (!IsGameName(name)) continue;
            if (name.EndsWith(".so", StringComparison.OrdinalIgnoreCase)) continue;
            if (!IsExecutable(file.FullName)) continue;
            return new GameInstall { Root = directory, Target = file.FullName };
        }
        return null;
    }

    static bool IsExecutable(string path)
    {
        if (OperatingSystem.IsWindows()) return File.Exists(path);
        try
        {
            var mode = File.GetUnixFileMode(path);
            return (mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
        }
        catch (Exception)
        {
            return File.Exists(path);
        }
    }

    public static IEnumerable<string> CandidateDirectories()
    {
        foreach (var library in SteamLibraries())
        {
            foreach (var name in FolderNames)
            {
                yield return Path.Combine(library, "steamapps", "common", name);
            }
        }

        if (OperatingSystem.IsMacOS())
        {
            yield return "/Applications/Into the Breach";
            yield return Path.Combine(RewindPaths.home(), "Applications", "Into the Breach");
        }
        else if (OperatingSystem.IsWindows())
        {
            foreach (var root in UninstallLocations())
            {
                yield return root;
            }
        }
    }

    static IEnumerable<string> SteamLibraries()
    {
        foreach (var root in SteamRoots())
        {
            yield return root;
            var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            string text;
            try
            {
                text = File.ReadAllText(vdf);
            }
            catch (Exception)
            {
                continue;
            }
            foreach (Match match in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
            {
                var path = match.Groups[1].Value.Replace("\\\\", "\\").Replace("\\/", "/");
                if (path.Length > 0) yield return path;
            }
        }
    }

    static IEnumerable<string> SteamRoots()
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var path in new[]
                     {
                         RegistryString(Microsoft.Win32.RegistryHive.CurrentUser, @"Software\Valve\Steam", "SteamPath"),
                         RegistryString(Microsoft.Win32.RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
                         RegistryString(Microsoft.Win32.RegistryHive.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath"),
                     })
            {
                if (!string.IsNullOrWhiteSpace(path)) yield return path!.Replace('/', '\\');
            }
            yield return @"C:\Program Files (x86)\Steam";
            yield return @"C:\Program Files\Steam";
            yield break;
        }

        if (OperatingSystem.IsMacOS())
        {
            yield return Path.Combine(RewindPaths.home(), "Library", "Application Support", "Steam");
            yield break;
        }

        yield return Path.Combine(RewindPaths.home(), ".steam", "steam");
        yield return Path.Combine(RewindPaths.home(), ".local", "share", "Steam");
        yield return Path.Combine(RewindPaths.home(), ".steam", "root");
        yield return Path.Combine(RewindPaths.home(), ".var", "app", "com.valvesoftware.Steam", "data", "Steam");
    }

    static string? RegistryString(Microsoft.Win32.RegistryHive hive, string key, string name)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var baseKey = Microsoft.Win32.RegistryKey.OpenBaseKey(hive, Microsoft.Win32.RegistryView.Registry64);
            using var sub = baseKey.OpenSubKey(key);
            return sub?.GetValue(name) as string;
        }
        catch (Exception)
        {
            return null;
        }
    }

    static IEnumerable<string> UninstallLocations()
    {
        if (!OperatingSystem.IsWindows()) yield break;
        var views = new[]
        {
            (Microsoft.Win32.RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Microsoft.Win32.RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Microsoft.Win32.RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        };
        foreach (var (hive, key) in views)
        {
            List<string> names;
            try
            {
                using var baseKey = Microsoft.Win32.RegistryKey.OpenBaseKey(hive, Microsoft.Win32.RegistryView.Default);
                using var sub = baseKey.OpenSubKey(key);
                if (sub == null) continue;
                names = sub.GetSubKeyNames().ToList();
            }
            catch (Exception)
            {
                continue;
            }

            foreach (var name in names)
            {
                string? display = null;
                string? location = null;
                try
                {
                    using var baseKey = Microsoft.Win32.RegistryKey.OpenBaseKey(hive, Microsoft.Win32.RegistryView.Default);
                    using var sub = baseKey.OpenSubKey(key + "\\" + name);
                    display = sub?.GetValue("DisplayName") as string;
                    location = sub?.GetValue("InstallLocation") as string;
                }
                catch (Exception)
                {
                    continue;
                }
                if (location == null || location.Length == 0) continue;
                if (display == null || !display.Contains("Into the Breach", StringComparison.OrdinalIgnoreCase)) continue;
                yield return location;
            }
        }
    }

    public static string? ExecutablePath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static void Start(RewindPaths paths, GameInstall install)
    {
        RememberRoot(paths, install.IsBundle ? install.Target : install.Root);

        if (install.IsBundle && OperatingSystem.IsMacOS())
        {
            var start = new ProcessStartInfo("open") { UseShellExecute = false };
            start.ArgumentList.Add("-a");
            start.ArgumentList.Add(install.Target);
            Process.Start(start);
            Log.Info("Started the game bundle: " + install.Target, "game");
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            try
            {
                var mode = File.GetUnixFileMode(install.Target);
                File.SetUnixFileMode(install.Target, mode | UnixFileMode.UserExecute);
            }
            catch (Exception)
            {
                // Not every file system reports modes; the game may still start.
            }
        }

        var info = new ProcessStartInfo(install.Target)
        {
            WorkingDirectory = install.Root,
            UseShellExecute = false,
        };
        Process.Start(info);
        Log.Info("Started the game: " + install.Target, "game");
    }

    /// <summary>Never force an exit unless the user explicitly confirmed the same process.</summary>
    public static void Stop(string? confirmedProcess = null, GameInstall? expected = null)
    {
        var processes = Running();
        try
        {
            if (processes.Count == 0) return;
            if (processes.Count != 1)
                throw new RewindException("E_GAME_RUNNING", "Close the extra game instances first");
            var process = processes[0];
            var executable = ExecutablePath(process);
            if (executable == null || expected == null ||
                !(expected.IsBundle
                    ? executable.StartsWith(expected.Target + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                    : string.Equals(executable, expected.Target, OperatingSystem.IsWindows()
                        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
                throw new RewindException("E_GAME_RUNNING", "Close the game manually to continue");
            var token = process.Id + "-" + process.StartTime.ToUniversalTime().Ticks;
            if (confirmedProcess != null)
            {
                if (confirmedProcess != token) throw new RewindException("E_GAME_RUNNING", "Game process changed");
                process.Kill();
            }
            else
            {
                if (!OperatingSystem.IsWindows() || !process.CloseMainWindow())
                    throw new ClosePendingException(token);
            }
            if (!process.WaitForExit(8000)) throw new ClosePendingException(token);
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    public static string? ReadNote(RewindPaths paths)
    {
        try
        {
            if (!File.Exists(paths.GameRootNotePath)) return null;
            var text = File.ReadAllText(paths.GameRootNotePath).Trim();
            return text.Length == 0 ? null : text;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static void RememberRoot(RewindPaths paths, string root)
    {
        try
        {
            Directory.CreateDirectory(paths.DataRoot);
            FileUpdate.WriteText(paths.GameRootNotePath, root);
        }
        catch (Exception ex)
        {
            Log.Warn("Could not remember the game folder: " + ex.Message, "game");
        }
    }

    public static string? SaveRootFor(RewindPaths paths, GameInstall install)
    {
        var save = SaveLocator.Resolve(null);
        if (Directory.Exists(save)) return save;
        return null;
    }

    static IEnumerable<DirectoryInfo> SafeDirectories(string path, string pattern)
    {
        try
        {
            return Directory.EnumerateDirectories(path, pattern).Select(p => new DirectoryInfo(p)).ToList();
        }
        catch (Exception)
        {
            return Array.Empty<DirectoryInfo>();
        }
    }

    static IEnumerable<FileInfo> SafeFiles(string path, string pattern)
    {
        try
        {
            return Directory.EnumerateFiles(path, pattern).Select(p => new FileInfo(p)).ToList();
        }
        catch (Exception)
        {
            return Array.Empty<FileInfo>();
        }
    }
}

/// <summary>A running game that did not exit after a normal close request.</summary>
public sealed class ClosePendingException(string token) : Exception("The game is still running")
{
    public string Token { get; } = token;
}
