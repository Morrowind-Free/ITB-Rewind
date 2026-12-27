namespace Rewind;

/// <summary>
/// Watches <c>saveData.lua.old</c> in every profile. The game rewrites that file while the
/// player saves, so copying it the moment it changes means the step the player just erased
/// is still on disk when the window is not fast enough.
/// </summary>
public sealed class TransientSaveWatcher : IDisposable
{
    readonly RewindPaths paths;
    readonly Dictionary<string, DateTime> lastAccepted = new(StringComparer.OrdinalIgnoreCase);
    readonly object gate = new();

    FileSystemWatcher? watcher;

    public TransientSaveWatcher(RewindPaths paths)
    {
        this.paths = paths;
    }

    public void Start()
    {
        if (watcher != null) return;
        if (!Directory.Exists(paths.SaveRoot)) return;
        try
        {
            Directory.CreateDirectory(paths.IncomingRoot);
            watcher = new FileSystemWatcher(paths.SaveRoot)
            {
                Filter = "saveData.lua.old",
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
            };
            watcher.Created += OnChanged;
            watcher.Changed += OnChanged;
            watcher.Renamed += OnRenamed;
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception ex)
        {
            watcher?.Dispose();
            watcher = null;
            Log.Warn("Could not watch the save folder: " + ex.Message, "watch");
        }
    }

    void OnRenamed(object sender, RenamedEventArgs e) => OnChanged(sender, e);

    void OnChanged(object sender, FileSystemEventArgs e)
    {
        var path = e.FullPath;
        if (!path.EndsWith("saveData.lua.old", StringComparison.OrdinalIgnoreCase)) return;

        var directory = Path.GetDirectoryName(path);
        if (directory == null) return;
        var profile = Path.GetFileName(directory);
        if (!RewindPaths.IsProfile(profile) || sender != watcher ||
            Path.GetDirectoryName(directory) != Path.TrimEndingDirectorySeparator(paths.SaveRoot)) return;

        lock (gate)
        {
            if (lastAccepted.TryGetValue(profile, out var last) && (DateTime.UtcNow - last).TotalMilliseconds < 1500)
                return;
            lastAccepted[profile] = DateTime.UtcNow;
        }

        ThreadPool.QueueUserWorkItem(_ => Capture(profile, path));
    }

    void Capture(string profile, string source)
    {
        try
        {
            RewindPaths.RejectLink(Path.GetDirectoryName(source)!);
            RewindPaths.RejectLink(source);
            RewindPaths.RejectLink(paths.IncomingRoot);
            if (!SnapshotStore.WaitStable(source, 12)) return;
            var info = new FileInfo(source);
            if (!info.Exists || info.Length <= 0) return;

            Directory.CreateDirectory(paths.IncomingRoot);
            var stamp = DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var copy = Path.Combine(paths.IncomingRoot, stamp + "-" + Environment.CurrentManagedThreadId + ".lua");
            File.Copy(source, copy, false);
            FileUpdate.WriteText(copy + ".profile", profile);
            Log.Info("Save in progress captured: " + profile, "watch");
        }
        catch (Exception ex)
        {
            Log.Warn("Could not capture a save in progress: " + ex.Message, "watch");
        }
    }

    public void Dispose()
    {
        if (watcher == null) return;
        watcher.EnableRaisingEvents = false;
        watcher.Dispose();
        watcher = null;
        lock (gate) lastAccepted.Clear();
    }
}
