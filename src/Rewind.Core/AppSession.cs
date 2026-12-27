using System.Globalization;
using System.Text.RegularExpressions;
using Rewind.Lua;

namespace Rewind;

/// <summary>Everything the window shows, produced off the UI thread.</summary>
public sealed class WorldState
{
    public List<SnapshotRow> Rows = new();
    public List<ProfileInfo> Profiles = new();
    public List<SnapshotRow> Backups = new();
    public string LastProfile = "";
    public string Scope = "";
    public string Profile = "";
    public string SaveRoot = "";
    public string? GameRoot;
    public string? GameTarget;
    public bool GameRunning;
    public bool SaveRootMissing;
    public string Language = "en";
    public string Notice = "";
    public int NoticeCount;
}

/// <summary>
/// The window's model: watches the save folder, keeps steps, and performs the actions the
/// buttons ask for. Every public member is safe to call from a worker thread.
/// </summary>
public sealed class AppSession : IDisposable
{
    readonly GameHost host;
    readonly RewindPaths paths;
    readonly SnapshotStore store;
    readonly RestoreService restore;
    readonly TransientSaveWatcher watcher;
    readonly object gate = new();
    readonly Dictionary<string, string> signatures = new(StringComparer.Ordinal);

    GameInstall? game;
    DateTime gameCheckedAt = DateTime.MinValue;
    bool wasRunning;
    DateTime nextSweep;
    bool autoCapture;
    int retentionDays;
    string? chosenGame;

    public AppSession(RewindPaths paths) : this(paths, GameHost.System) { }

    internal AppSession(RewindPaths paths, GameHost host)
    {
        this.host = host;
        this.paths = paths;
        store = new SnapshotStore(paths);
        restore = new RestoreService(paths, store, host.IsRunning);
        watcher = new TransientSaveWatcher(paths);
    }

    public RewindPaths Paths => paths;

    public SnapshotStore Store => store;

    public string? GameTarget => game?.Target;

    public WorldState State { get; private set; } = new();

    public string LastError { get; private set; } = "";

    public void Initialize()
    {
        paths.EnsureDirectories();
        Log.Open(paths.DataRoot);

        var preferences = UiState.Load(paths.UiStatePath);
        autoCapture = preferences.AutoCapture;
        retentionDays = preferences.RetentionDays;
        Baseline();
        wasRunning = host.IsRunning();
        Sync();
    }

    void Baseline()
    {
        signatures.Clear();
        foreach (var file in store.WatchFiles())
            signatures[file.FullName] = SnapshotStore.SignatureText(file.FullName);
    }

    public void Configure(bool capture, int days)
    {
        lock (gate)
        {
            if (autoCapture != capture)
            {
                autoCapture = capture;
                watcher.Dispose();
                Baseline();
            }
            retentionDays = days;
            nextSweep = DateTime.MinValue;
        }
    }

    public void SelectFolder(bool gameFolder, string path)
    {
        lock (gate)
        {
            if (gameFolder)
            {
                game = GameService.Require(path);
                chosenGame = game.IsBundle ? game.Target : game.Root;
                GameService.RememberRoot(paths, game.IsBundle ? game.Target : game.Root);
            }
            else
            {
                paths.ChooseSaves(path);
                watcher.Dispose();
                Baseline();
            }
        }
    }

    public WorldState Sync()
    {
        lock (gate)
        {
            var notice = "";
            var count = 0;

            try
            {
                var made = autoCapture ? store.ReceiveIncoming(paths.IncomingRoot) : [];
                if (made.Count > 0)
                {
                    notice = "saved";
                    count = made.Count;
                }

                if (autoCapture) watcher.Start();
                var lastProfile = LastProfile;
                var files = autoCapture ? store.WatchFiles() : [];
                var present = files.Select(file => file.FullName).ToHashSet(StringComparer.Ordinal);
                var changed = new Dictionary<string, string>(StringComparer.Ordinal);
                var directories = new HashSet<string>(StringComparer.Ordinal);
                foreach (var key in signatures.Keys.Where(key => !present.Contains(key)).ToArray())
                {
                    signatures.Remove(key);
                    if (autoCapture && Path.GetDirectoryName(key) is { } parent)
                    {
                        // Remember a removal until capture succeeds, even if the remaining files did not change.
                        signatures.Remove(Path.Combine(parent, "saveData.lua"));
                    }
                }
                foreach (var file in files)
                {
                    var signature = SnapshotStore.SignatureText(file.FullName);
                    if (signatures.TryGetValue(file.FullName, out var previous) && signature == previous) continue;
                    if (file.DirectoryName == null) continue;
                    directories.Add(file.DirectoryName);
                    changed[file.FullName] = signature;
                }

                string? failure = null;
                foreach (var directory in directories)
                {
                    try
                    {
                        if (!File.Exists(Path.Combine(directory, "saveData.lua"))) continue;
                        var result = store.Capture(directory);
                        foreach (var file in changed)
                            if (Path.GetDirectoryName(file.Key) == directory) signatures[file.Key] = file.Value;
                        if (result.State is CaptureState.Created or CaptureState.Revived)
                        {
                            notice = "saved";
                            count++;
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RewindException)
                    {
                        failure = ex.Message;
                        if (failure != LastError) Log.Warn("Capture pending: " + ex.Message, "session");
                    }
                }

                if (lastProfile.Length > 0) store.AttachScreens("profile_" + lastProfile);

                var running = host.IsRunning();
                if (wasRunning && !running && count == 0)
                {
                    notice = "stopped";
                    count = 1;
                }
                wasRunning = running;

                if ((DateTime.UtcNow - gameCheckedAt).TotalSeconds > 30 || (running && game == null))
                {
                    game = host.Find(paths, chosenGame);
                    gameCheckedAt = DateTime.UtcNow;
                }

                if (DateTime.UtcNow >= nextSweep)
                {
                    store.Retention(retentionDays);
                    nextSweep = DateTime.UtcNow.AddHours(6);
                }

                var rows = store.List();
                var profiles = restore.Profiles();
                foreach (var info in profiles)
                {
                    var candidates = rows.Where(row => row.Profile == info.Name && !row.IsRecycled &&
                        row.Health != SaveHealth.Damaged).ToList();
                    var current = candidates.LastOrDefault(row => info.DiskHash.Length > 0 && row.FilesHash == info.DiskHash);
                    if (current != null)
                    {
                        current.Current = true;
                        info.CurrentId = current.Id;
                    }
                    if (info.CurrentRun.Length == 0)
                    {
                        var head = store.Head(info.Name);
                        info.CurrentRun = candidates.Find(row => row.Id == head)?.Run ?? "";
                    }
                }
                var backups = restore.Backups();
                foreach (var name in rows.Concat(backups).Select(row => row.Profile).Distinct(StringComparer.Ordinal))
                {
                    if (profiles.All(info => info.Name != name))
                        profiles.Add(new ProfileInfo { Name = name, Display = name });
                }
                var language = ReadLanguage();
                LastError = failure ?? "";

                State = new WorldState
                {
                    Rows = rows,
                    Backups = backups,
                    Profiles = profiles,
                    LastProfile = lastProfile,
                    Scope = State.Scope,
                    Profile = State.Profile,
                    SaveRoot = paths.SaveRoot,
                    GameRoot = game?.Root,
                    GameTarget = game?.Target,
                    GameRunning = running,
                    SaveRootMissing = !paths.HasSaveRoot(),
                    Language = language,
                    Notice = failure == null ? notice : "error",
                    NoticeCount = count,
                };
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                Log.Error("Sync failed: " + ex, "session");
                State.Notice = "error";
                return State;
            }

            return State;
        }
    }

    public string ReadLanguage()
    {
        var settings = Path.Combine(paths.SaveRoot, "settings.lua");
        try
        {
            if (!File.Exists(settings)) return State.Language.Length > 0 ? State.Language : "en";
            var text = File.ReadAllText(settings);
            var match = Regex.Match(text, "\\[\"language\"\\]\\s*=\\s*(-?\\d+)");
            if (!match.Success) return "en";
            return Strings.FromIndex(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
        }
        catch (Exception)
        {
            return "en";
        }
    }

    public void CacheFrame(string profileName, byte[] png)
    {
        if (!RewindPaths.IsProfile(profileName) || png.Length == 0) return;
        var path = Path.Combine(paths.ScreenCacheRoot, profileName + ".png");
        RewindPaths.RejectLink(paths.ScreenCacheRoot);
        using var update = new FileUpdate();
        update.Stage(path, temp => File.WriteAllBytes(temp, png));
        update.Commit();
    }

    public void SetScope(string scope, string profile)
    {
        lock (gate)
        {
            State.Scope = scope;
            State.Profile = profile;
        }
    }

    /// <summary>Start the game, or bring the running one forward.</summary>
    public void Open(string profile)
    {
        lock (gate)
        {
            if (host.IsRunning()) return;
            game = host.Find(paths, chosenGame) ?? game;
            if (game == null) throw new RewindException("E_GAME_MISSING", "Into the Breach was not found");
            host.Start(paths, game);
            gameCheckedAt = DateTime.UtcNow;
        }
    }

    public CaptureResult Capture(string profile)
    {
        lock (gate)
        {
            if (!RewindPaths.IsProfile(profile))
                throw new RewindException("E_PROFILE", "Select a profile first");
            var directory = Path.Combine(paths.SaveRoot, profile);
            var source = Path.Combine(directory, "saveData.lua");
            if (!File.Exists(source)) throw new RewindException("E_NOT_FOUND", "No saved game for " + profile);
            var signature = SnapshotStore.SignatureText(source);
            var result = store.Capture(directory, manual: true);
            signatures[source] = signature;
            return result;
        }
    }

    public RestoreOutcome Restore(string source, string profile, bool backup = false, string? confirmedProcess = null, bool allowClose = false, RestoreReview? review = null)
    {
        lock (gate)
        {
            restore.Preflight(source, profile, backup, review);
            if (host.IsRunning())
            {
                if (!allowClose) throw new RewindException("E_GAME_RUNNING", "Game started, review the restore again");
                game ??= host.Find(paths, chosenGame);
                host.Stop(confirmedProcess, game);
            }

            var current = Path.Combine(paths.SaveRoot, profile, "saveData.lua");
            if (!restore.WaitForProfile(profile))
                throw new RewindException("E_SAVE_UNSTABLE", "The game has not finished saving");
            watcher.Dispose();
            if (backup) restore.RestoreBackup(source, profile, review);
            else restore.Restore(source, review);

            try
            {
                foreach (var key in signatures.Keys.Where(k => Path.GetDirectoryName(k) == Path.GetDirectoryName(current)).ToArray())
                    signatures.Remove(key);
                foreach (var file in store.WatchFiles().Where(f => f.Directory?.Name == profile))
                    signatures[file.FullName] = SnapshotStore.SignatureText(file.FullName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn("Restored but could not refresh file signatures: " + ex.Message, "session");
            }
            var profileSelected = false;
            var launched = false;
            try
            {
                restore.SetLastProfile(profile);
                profileSelected = true;
            }
            catch (Exception ex)
            {
                Log.Warn("Restored but could not set profile: " + ex.Message, "session");
            }
            try
            {
                game = host.Find(paths, chosenGame) ?? game;
                if (game != null && profileSelected && !host.IsRunning())
                {
                    host.Start(paths, game);
                    launched = true;
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Restored but could not launch: " + ex.Message, "session");
            }
            gameCheckedAt = DateTime.UtcNow;
            return new RestoreOutcome(restore.LastBackup, profileSelected, launched);
        }
    }

    public void SetNote(string snapshotDirectory, string? note)
    {
        lock (gate) store.SetNote(snapshotDirectory, note);
    }

    public void SetProtected(string snapshotDirectory, bool protect)
    {
        lock (gate) store.SetProtected(snapshotDirectory, protect);
    }

    public void Delete(string snapshotDirectory)
    {
        lock (gate) store.Trash(snapshotDirectory);
    }

    public void Recover(string snapshotDirectory)
    {
        lock (gate) store.Recover(snapshotDirectory);
    }

    public void Purge(string snapshotDirectory)
    {
        lock (gate) store.RemoveSnapshot(snapshotDirectory);
    }

    public string SaveFolder => paths.SaveRoot;

    public string DataFolder => paths.DataRoot;

    public string LastProfile => restore.LastProfile();

    public void Dispose()
    {
        watcher.Dispose();
    }
}

/// <summary>Separate the durable restore from optional profile selection and game launch.</summary>
public sealed record RestoreOutcome(string? BackupPath, bool ProfileSelected, bool LaunchRequested);

/// <summary>Desktop process operations. Tests provide a private host that cannot control the real game.</summary>
internal sealed record GameHost(
    Func<bool> IsRunning,
    Func<RewindPaths, string?, GameInstall?> Find,
    Action<string?, GameInstall?> Stop,
    Action<RewindPaths, GameInstall> Start)
{
    internal static GameHost System { get; } = new(GameService.IsRunning, GameService.Find, GameService.Stop, GameService.Start);
}
