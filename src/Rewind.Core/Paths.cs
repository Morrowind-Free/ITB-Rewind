using System.Runtime.InteropServices;

namespace Rewind;

/// <summary>Per-user locations, resolved once and passed to every service.</summary>
public sealed class RewindPaths
{
    public RewindPaths(string dataRoot, string saveRoot)
    {
        DataRoot = System.IO.Path.GetFullPath(dataRoot);
        SaveRoot = System.IO.Path.GetFullPath(saveRoot);
    }

    public string DataRoot { get; }

    public string SaveRoot { get; private set; }

    public string SnapshotRoot => System.IO.Path.Combine(DataRoot, "snapshots");

    public string BackupRoot => System.IO.Path.Combine(DataRoot, "restore-backups");

    public string IncomingRoot => System.IO.Path.Combine(DataRoot, "incoming");

    public string ScreenCacheRoot => System.IO.Path.Combine(DataRoot, "screen-cache");

    public string LogPath => System.IO.Path.Combine(DataRoot, "log.txt");

    public string UiStatePath => System.IO.Path.Combine(DataRoot, "window-ui.txt");

    public string ShowRequestPath => System.IO.Path.Combine(DataRoot, "window-show.txt");

    public string SaveRootNotePath => Path.Combine(DataRoot, "save-root.txt");

    internal void ChooseSaves(string path)
    {
        var root = SaveLocator.Resolve(path);
        RequireSaveRoot(root);
        FileUpdate.WriteText(SaveRootNotePath, root);
        SaveRoot = root;
    }

    public bool HasSaveRoot()
    {
        try { RequireSaveRoot(SaveRoot); return true; }
        catch (Exception ex) when (ex is RewindException or IOException or UnauthorizedAccessException) { return false; }
    }

    internal void RequireSaveRoot(string root)
    {
        if (!Directory.Exists(root))
            throw new RewindException("E_SAVE_DIR", "The save folder is missing. Choose an existing game save folder.");
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var info = new DirectoryInfo(full);
        var resolved = info.ResolveLinkTarget(true)?.FullName ?? full;
        foreach (var archive in new[] { DataRoot, SnapshotRoot, BackupRoot, IncomingRoot, ScreenCacheRoot })
        {
            var canonical = Path.TrimEndingDirectorySeparator(archive);
            if (resolved.Equals(canonical, comparison) || full.Equals(canonical, comparison)
                || archive != DataRoot && (full.StartsWith(canonical + Path.DirectorySeparatorChar, comparison)
                    || resolved.StartsWith(canonical + Path.DirectorySeparatorChar, comparison)))
                throw new RewindException("E_SAVE_DIR", "Rewind's own storage cannot be used as the live save folder.");
        }
        if (File.Exists(Path.Combine(full, "settings.lua"))) return;
        foreach (var profile in info.EnumerateDirectories("profile_*"))
        {
            if (!IsProfile(profile.Name) || profile.LinkTarget != null) continue;
            if (File.Exists(Path.Combine(profile.FullName, "profile.lua")) || File.Exists(Path.Combine(profile.FullName, "saveData.lua")))
                return;
        }
        throw new RewindException("E_SAVE_DIR", "Choose the folder with settings.lua or a game profile containing save files.");
    }

    public string GameRootNotePath => System.IO.Path.Combine(DataRoot, "game-root.txt");

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(SnapshotRoot);
        Directory.CreateDirectory(BackupRoot);
        Directory.CreateDirectory(IncomingRoot);
        Directory.CreateDirectory(ScreenCacheRoot);
    }

    /// <summary>Data directory defaults, in the order the platform prefers.</summary>
    public static string DefaultDataRoot()
    {
        var overridden = Environment.GetEnvironmentVariable("REWIND_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(overridden)) return trimmed(overridden);

        if (OperatingSystem.IsWindows())
        {
            return System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ITB-Rewind");
        }
        if (OperatingSystem.IsMacOS())
        {
            return System.IO.Path.Combine(home(), "Library", "Application Support", "ITB-Rewind");
        }
        var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrWhiteSpace(xdg)) return System.IO.Path.Combine(trimmed(xdg), "ITB-Rewind");
        return System.IO.Path.Combine(home(), ".local", "share", "ITB-Rewind");
    }

    public static RewindPaths Create(string? saveRoot = null, string? dataRoot = null)
    {
        var data = string.IsNullOrWhiteSpace(dataRoot) ? DefaultDataRoot() : trimmed(dataRoot!);
        var note = Path.Combine(data, "save-root.txt");
        if (string.IsNullOrWhiteSpace(saveRoot) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("REWIND_SAVE_DIR"))
            && File.Exists(note)) saveRoot = File.ReadAllText(note).Trim();
        var save = string.IsNullOrWhiteSpace(saveRoot) ? SaveLocator.Resolve(null) : trimmed(saveRoot!);
        return new RewindPaths(data, save);
    }

    internal static string home()
    {
        var value = Environment.GetEnvironmentVariable("HOME");
        if (!string.IsNullOrWhiteSpace(value)) return trimmed(value);
        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    internal static bool IsProfile(string name) =>
        name.StartsWith("profile_", StringComparison.Ordinal) && name.Length > "profile_".Length
        && !name.EndsWith('.') && !name.EndsWith(' ')
        && name.IndexOfAny(['/', '\\', ':', '"', '<', '>', '|', '?', '*']) < 0
        && !name.Any(char.IsControl);

    internal static void RejectLink(string path)
    {
        if (new FileInfo(path).LinkTarget != null || new DirectoryInfo(path).LinkTarget != null)
            throw new RewindException("E_SNAPSHOT_PATH", "Unexpected link: " + path);
    }

    internal string SnapshotProfile(string directory)
    {
        var step = new DirectoryInfo(directory);
        var profile = step.Parent;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (profile?.Parent == null || !string.Equals(profile.Parent.FullName, SnapshotRoot, comparison)
            || !IsProfile(profile.Name))
            throw new RewindException("E_SNAPSHOT_PATH", "Not a snapshot folder: " + directory);
        RejectLink(SnapshotRoot);
        RejectLink(profile.FullName);
        RejectLink(step.FullName);
        return profile.Name;
    }

    static string trimmed(string value) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(value.Trim().Trim('"')));
}

/// <summary>Finds the folder the game keeps its profiles in.</summary>
public static class SaveLocator
{
    /// <summary>Folders the game has used on this and other platforms.</summary>
    public static IReadOnlyList<string> Candidates()
    {
        var list = new List<string>();
        void add(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var full = System.IO.Path.GetFullPath(path);
            if (!list.Contains(full, StringComparer.OrdinalIgnoreCase)) list.Add(full);
        }

        var overridden = Environment.GetEnvironmentVariable("REWIND_SAVE_DIR");
        if (!string.IsNullOrWhiteSpace(overridden)) add(overridden!);

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (OperatingSystem.IsWindows()) add(System.IO.Path.Combine(documents, "My Games", "Into the Breach"));

        if (OperatingSystem.IsMacOS())
        {
            var support = System.IO.Path.Combine(RewindPaths.home(), "Library", "Application Support");
            // The native Mac build uses the name without spaces.
            add(System.IO.Path.Combine(support, "IntoTheBreach"));
            add(System.IO.Path.Combine(support, "Into the Breach"));
            add(System.IO.Path.Combine(support, "Subset Games", "Into the Breach"));
        }
        else if (!OperatingSystem.IsWindows())
        {
            var data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            var share = string.IsNullOrWhiteSpace(data)
                ? System.IO.Path.Combine(RewindPaths.home(), ".local", "share")
                : data!;
            add(System.IO.Path.Combine(share, "IntoTheBreach"));
            add(System.IO.Path.Combine(share, "Into the Breach"));
            add(System.IO.Path.Combine(RewindPaths.home(), ".config", "unity3d", "Subset Games", "Into the Breach"));
            // Proton keeps the Windows layout inside the prefix.
            add(System.IO.Path.Combine(
                RewindPaths.home(), ".steam", "steam", "steamapps", "compatdata",
                "590380", "pfx", "drive_c", "users", "steamuser", "Documents", "My Games", "Into the Breach"));
        }

        if (!OperatingSystem.IsWindows() && documents.Length > 0)
            add(Path.Combine(documents, "My Games", "Into the Breach"));
        return list;
    }

    /// <summary>The folder that actually holds profiles, else the first existing one, else the default.</summary>
    public static string Resolve(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
        {
            var given = System.IO.Path.GetFullPath(explicitRoot!.Trim().Trim('"'));
            if (!Directory.Exists(given)) throw new RewindException("E_SAVE_DIR", "Save folder not found: " + given);
            return given;
        }

        var requested = Environment.GetEnvironmentVariable("REWIND_SAVE_DIR");
        if (!string.IsNullOrWhiteSpace(requested)) return Path.GetFullPath(requested.Trim().Trim('"'));

        var candidates = Candidates();
        foreach (var candidate in candidates)
        {
            if (!Directory.Exists(candidate)) continue;
            try
            {
                if (Directory.EnumerateDirectories(candidate, "profile_*").Any()) return candidate;
            }
            catch (IOException)
            {
                // Unreadable folders are skipped, not fatal.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate)) return candidate;
        }
        return candidates[0];
    }

    public static bool LooksLikeSaveRoot(string directory)
    {
        try
        {
            return Directory.Exists(directory)
                && Directory.EnumerateDirectories(directory, "profile_*").Any();
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static string Describe()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return @"%USERPROFILE%\Documents\My Games\Into The Breach";
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            return "~/Library/Application Support/IntoTheBreach";
        return "~/.local/share/IntoTheBreach";
    }
}

/// <summary>An expected, user-facing failure. The code is stable; the message is English.</summary>
public sealed class RewindException : Exception
{
    public RewindException(string code, string message, Exception? inner = null)
        : base(code + ": " + message, inner)
    {
        Code = code;
    }

    public string Code { get; }
}
