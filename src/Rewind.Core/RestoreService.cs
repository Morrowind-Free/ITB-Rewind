using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Rewind.Lua;

namespace Rewind;

/// <summary>The bytes and warning level displayed on the restore confirmation screen.</summary>
public sealed record RestoreReview(string SourceHash, SaveHealth Health, string DiskHash);

public sealed class ProfileInfo
{
    public string Name = "";
    public string Path = "";
    public string Display = "";
    public bool HasSave;
    public SaveNode? Disk;
    public string CurrentRun = "";
    public string CurrentId = "";
    public string DiskHash = "";
    public bool ReadError;
}

/// <summary>Writing a kept step back over the profile, after backing up what was there.</summary>
public sealed class RestoreService
{
    static readonly string[] StaleAfterRestore =
    {
        "undoSave.lua.backup", "undoLastSave.lua", "saveData.lua.backup",
        "saveData.lua.old", "profile.lua.backup",
    };

    readonly RewindPaths paths;
    readonly SnapshotStore store;
    readonly Func<bool> gameRunning;

    public RestoreService(RewindPaths paths, SnapshotStore store) : this(paths, store, GameService.IsRunning) { }

    internal RestoreService(RewindPaths paths, SnapshotStore store, Func<bool> gameRunning)
    {
        this.gameRunning = gameRunning;
        this.paths = paths;
        this.store = store;
    }

    static readonly string[] ProfileFiles = ["saveData.lua", "profile.lua", "undoSave.lua"];
    // Keep this order stable. Existing backup checksums depend on it.
    static readonly string[] AllFiles = [.. ProfileFiles, .. StaleAfterRestore];
    static readonly Regex BackupName = new(@"^\d{8}-\d{6}(-\d+)?$");
    public string? LastBackup { get; private set; }

    static string Digest(string directory)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in AllFiles)
        {
            var file = Path.Combine(directory, name);
            RewindPaths.RejectLink(file);
            if (!File.Exists(file)) { hash.AppendData([0]); continue; }
            using var input = File.OpenRead(file);
            hash.AppendData([1]);
            hash.AppendData(SHA256.HashData(input));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    public List<string> BackupProfileFiles(string profileDirectory)
    {
        LastBackup = null;
        var copied = new List<string>();
        var profile = new DirectoryInfo(profileDirectory);
        if (!profile.Exists) return copied;
        if (!RewindPaths.IsProfile(profile.Name))
            throw new RewindException("E_PROFILE", "Invalid profile folder");
        var root = Path.Combine(paths.BackupRoot, profile.Name);
        RewindPaths.RejectLink(paths.BackupRoot);
        RewindPaths.RejectLink(root);
        RewindPaths.RejectLink(profile.FullName);

        var stamp = DateTime.Now;
        string destination;
        do
        {
            destination = Path.Combine(root, stamp.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture));
            stamp = stamp.AddTicks(1);
        } while (Directory.Exists(destination));

        Directory.CreateDirectory(root);
        var staging = Directory.CreateDirectory(Path.Combine(root, ".pending-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            foreach (var name in AllFiles)
            {
                var source = Path.Combine(profile.FullName, name);
                RewindPaths.RejectLink(source);
                if (!File.Exists(source)) continue;
                File.Copy(source, Path.Combine(staging, name));
                copied.Add(name);
            }
            if (copied.Count == 0) return copied;
            var digest = Digest(staging);
            if (digest != Digest(profile.FullName))
                throw new RewindException("E_SAVE_UNSTABLE", "Profile changed during backup");
            File.WriteAllText(Path.Combine(staging, "rewind.sha256"), digest);
            Directory.Move(staging, destination);
            LastBackup = destination;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
        return copied;
    }

    public void RemoveExtraBackups(string? onlyProfile = null)
    {
        if (!Directory.Exists(paths.BackupRoot)) return;
        RewindPaths.RejectLink(paths.BackupRoot);
        foreach (var profile in new DirectoryInfo(paths.BackupRoot).EnumerateDirectories("profile_*"))
        {
            if (profile.LinkTarget != null || onlyProfile != null && profile.Name != onlyProfile) continue;
            var backups = profile.EnumerateDirectories()
                .Where(dir => dir.LinkTarget == null && BackupName.IsMatch(dir.Name))
                .OrderByDescending(dir => dir.FullName == LastBackup)
                .ThenByDescending(dir => dir.Name[..15], StringComparer.Ordinal)
                .ThenByDescending(dir => dir.Name.Length)
                .ThenByDescending(dir => dir.Name, StringComparer.Ordinal);
            foreach (var dir in backups.Skip(RewindInfo.BackupKeep))
            {
                if (dir.EnumerateFileSystemInfos().Any(entry =>
                    entry.LinkTarget != null || entry is DirectoryInfo ||
                    (entry.Name != "rewind.sha256" && !AllFiles.Contains(entry.Name)))) continue;
                Directory.Delete(dir.FullName, true);
                Log.Info("Removed oldest backup: " + dir.FullName, "save");
            }
        }
    }

    public bool WaitForProfile(string profile)
    {
        var dir = Path.Combine(paths.SaveRoot, profile);
        string? previous = null;
        for (int i = 0; i < 25; i++)
        {
            try
            {
                var current = Digest(dir);
                if (current == previous) return true;
                previous = current;
            }
            catch (IOException) { previous = null; }
            Thread.Sleep(120);
        }
        return false;
    }

    // Only the list uses metadata caches. Restore rechecks the actual bytes.
    readonly Dictionary<string, (string Stamp, SaveHealth Health, string Digest)> backupCache = new();
    readonly Dictionary<string, (string Stamp, string Digest, bool Error)> profileCache = new();

    static string Stamp(string path, IEnumerable<string> names) =>
        string.Join("|", names.Select(name => SnapshotStore.SignatureText(Path.Combine(path, name))));

    public List<SnapshotRow> Backups()
    {
        var rows = new List<SnapshotRow>();
        if (!Directory.Exists(paths.BackupRoot)) return rows;
        RewindPaths.RejectLink(paths.BackupRoot);
        foreach (var profile in new DirectoryInfo(paths.BackupRoot).EnumerateDirectories("profile_*"))
        {
            if (profile.LinkTarget != null || !RewindPaths.IsProfile(profile.Name)) continue;
            foreach (var dir in profile.EnumerateDirectories().Where(d => d.LinkTarget == null && BackupName.IsMatch(d.Name)))
            {
                var row = new SnapshotRow
                {
                    Profile = profile.Name,
                    Id = profile.Name + "/" + dir.Name,
                    Path = dir.FullName,
                    Kind = "manual",
                    Captured = dir.Name,
                };
                DateTime.TryParseExact(dir.Name[..15], "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out row.When);
                try
                {
                    var stamp = Stamp(row.Path, AllFiles.Append("rewind.sha256"));
                    if (!backupCache.TryGetValue(row.Path, out var check) || check.Stamp != stamp)
                    {
                        if (backupCache.Count >= 256) backupCache.Clear();
                        check = (stamp, CheckBackup(row.Path, profile.Name, out var digest), digest);
                        backupCache[row.Path] = check;
                    }
                    row.Health = check.Health;
                    row.FilesHash = check.Digest;
                    row.NoActiveRun = !File.Exists(Path.Combine(dir.FullName, "saveData.lua"));
                    var node = store.ReadNode(Path.Combine(dir.FullName, "saveData.lua"));
                    row.Kind = node.Kind;
                    row.Turn = node.Turn;
                    row.Island = node.Island;
                    row.Name = node.Name;
                    row.Network = node.Network;
                    row.NetworkMax = node.NetworkMax;
                    row.MechHp = node.MechHp;
                    row.Label = node.Label;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RewindException)
                {
                    row.Health = SaveHealth.Damaged;
                    row.Issue = ex.Message;
                }
                rows.Add(row);
            }
        }
        return rows.OrderByDescending(r => r.When).ThenByDescending(r => r.Id.Length)
            .ThenByDescending(r => r.Id, StringComparer.Ordinal).ToList();
    }

    SaveHealth CheckBackup(string directory, string profile, out string digest)
    {
        var dir = new DirectoryInfo(directory);
        if (!RewindPaths.IsProfile(profile) || !BackupName.IsMatch(dir.Name) ||
            dir.Parent?.Name != profile || dir.Parent.Parent?.FullName != paths.BackupRoot)
            throw new RewindException("E_SNAPSHOT_PATH", "Invalid backup directory");
        RewindPaths.RejectLink(paths.BackupRoot);
        RewindPaths.RejectLink(dir.Parent.FullName);
        RewindPaths.RejectLink(directory);
        var checksum = Path.Combine(directory, "rewind.sha256");
        RewindPaths.RejectLink(checksum);
        digest = Digest(directory);
        if (File.Exists(checksum) && File.ReadAllText(checksum).Trim() != digest)
            throw new RewindException("E_SNAPSHOT_HASH", "Backup files have changed");
        SnapshotStore.ValidateCompanions(directory);
        var save = Path.Combine(directory, "saveData.lua");
        if (!File.Exists(save))
        {
            if (File.Exists(checksum) && File.Exists(Path.Combine(directory, "profile.lua"))) return SaveHealth.Unverified;
            throw new RewindException("E_SNAPSHOT_INCOMPLETE", "No save in backup");
        }
        var health = SaveInspection.Inspect(File.ReadAllText(save));
        if (health == SaveHealth.Damaged)
            throw new RewindException("E_SNAPSHOT_STRUCTURE", "Damaged backup");
        return File.Exists(checksum) ? health : SaveHealth.Unverified;
    }

    public string Validate(string snapshotDirectory) => Validate(snapshotDirectory, out _);

    public SaveHealth Verify(string snapshotDirectory)
    {
        Validate(snapshotDirectory, out var result);
        return result.Health;
    }

    string Validate(string snapshotDirectory, out (SaveHealth Health, string Hash) result)
    {
        var profile = paths.SnapshotProfile(snapshotDirectory);
        var manifest = Path.Combine(snapshotDirectory, "manifest.lua");
        RewindPaths.RejectLink(manifest);
        if (!File.Exists(manifest) || !File.Exists(Path.Combine(snapshotDirectory, "saveData.lua")))
            throw new RewindException("E_SNAPSHOT_INCOMPLETE", "The snapshot is incomplete");
        var fields = ManifestFile.Read(manifest);
        if (fields.Profile.Length > 0 && fields.Profile != profile)
            throw new RewindException("E_SNAPSHOT_PROFILE", "Snapshot profile does not match its folder");
        result = store.InspectFiles(snapshotDirectory, fields, refresh: true);
        RewindPaths.RejectLink(Path.Combine(paths.SaveRoot, profile));
        return profile;
    }

    public void Preflight(string source, string profile, bool backup, RestoreReview? review = null)
    {
        CheckRestore(source, profile, backup, review);
        RewindPaths.RejectLink(paths.BackupRoot);
        foreach (var name in AllFiles)
        {
            var file = Path.Combine(paths.SaveRoot, profile, name);
            RewindPaths.RejectLink(file);
            if (Directory.Exists(file) || File.Exists(file) && File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly))
                throw new RewindException("E_SAVE_WRITE", "Cannot replace " + name);
        }
        foreach (var root in new[] { paths.SaveRoot, paths.BackupRoot })
        {
            var directory = Path.Combine(root, profile);
            RewindPaths.RejectLink(directory);
            var probeRoot = Directory.Exists(directory) ? directory : root;
            using var probe = new FileStream(Path.Combine(probeRoot, ".rewind-probe-" + Guid.NewGuid().ToString("N")),
                FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
    }

    string CheckRestore(string source, string profile, bool backup, RestoreReview? review)
    {
        string hash;
        SaveHealth health;
        if (backup)
            health = CheckBackup(source, profile, out hash);
        else
        {
            if (Validate(source, out var result) != profile)
                throw new RewindException("E_SNAPSHOT_PROFILE", "The selected profile changed");
            (health, hash) = result;
            if (File.Exists(Path.Combine(source, ".rewind-trash")) ||
                ManifestFile.Read(Path.Combine(source, "manifest.lua")).Group == "recycle")
                throw new RewindException("E_SNAPSHOT_TRASH", "Recover this step first");
        }

        paths.RequireSaveRoot(paths.SaveRoot);
        var directory = Path.Combine(paths.SaveRoot, profile);
        RewindPaths.RejectLink(directory);
        if (review != null)
        {
            var disk = Directory.Exists(directory) ? SnapshotStore.FilesHash(directory, allowEmpty: true) : "";
            if (review.SourceHash != hash || review.Health != health || review.DiskHash != disk)
                throw new RewindException("E_REVIEW_CHANGED", "Current or selected save changed. Compare again before restoring.");
        }
        return hash;
    }

    public string Restore(string snapshotDirectory, RestoreReview? review = null) =>
        WriteProfile(snapshotDirectory, paths.SnapshotProfile(snapshotDirectory), false, review);

    public string RestoreBackup(string directory, string profile, RestoreReview? review = null) =>
        WriteProfile(directory, profile, true, review);

    string WriteProfile(string sourceDirectory, string profile, bool backup, RestoreReview? review)
    {
        if (gameRunning()) throw new RewindException("E_GAME_RUNNING", "Quit the game before restoring");
        var sourceHash = CheckRestore(sourceDirectory, profile, backup, review);
        var directory = Path.Combine(paths.SaveRoot, profile);
        var existed = Directory.Exists(directory);
        Directory.CreateDirectory(directory);

        using var update = new FileUpdate();
        var before = Digest(directory);
        foreach (var name in AllFiles)
        {
            var source = Path.Combine(sourceDirectory, name);
            var target = Path.Combine(directory, name);
            if ((backup || ProfileFiles.Contains(name)) && File.Exists(source))
                update.Stage(target, temp => File.Copy(source, temp));
            else if (name != "profile.lua" || backup && File.Exists(Path.Combine(sourceDirectory, "rewind.sha256")))
                update.Stage(target, null);
        }
        if (sourceHash != CheckRestore(sourceDirectory, profile, backup, existed ? review : null))
            throw new RewindException("E_SAVE_UNSTABLE", "Restore source changed");
        var kept = BackupProfileFiles(directory);
        Log.Info("Backed up before restore: " + string.Join(", ", kept), "save");
        if (gameRunning()) throw new RewindException("E_GAME_RUNNING", "The game started during restore");
        if (Digest(directory) != before) throw new RewindException("E_SAVE_UNSTABLE", "The save changed during restore");
        update.Commit();

        try
        {
            var restoredHash = backup ? SnapshotStore.FilesHash(directory) : "";
            var head = backup ? store.List(false).LastOrDefault(row => row.Profile == profile
                && row.Health != SaveHealth.Damaged && !row.IsRecycled && row.FilesHash == restoredHash)?.Id ?? "" : profile + "/" + Path.GetFileName(sourceDirectory);
            store.Remember(profile, head);
            if (LastBackup != null) RemoveExtraBackups(profile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RewindException)
        {
            Log.Warn("Post-restore maintenance: " + ex.Message, "save");
        }
        Log.Info("Restored " + sourceDirectory + " to " + directory, "save");
        return directory;
    }

    public List<ProfileInfo> Profiles()
    {
        var rows = new List<ProfileInfo>();
        if (!Directory.Exists(paths.SaveRoot)) return rows;

        foreach (var dir in Directory.EnumerateDirectories(paths.SaveRoot))
        {
            var name = System.IO.Path.GetFileName(dir);
            if (!RewindPaths.IsProfile(name) || new DirectoryInfo(dir).LinkTarget != null) continue;
            var info = new ProfileInfo { Name = name, Path = dir, Display = name };
            rows.Add(info);
            try
            {
                var save = Path.Combine(dir, "saveData.lua");
                info.Display = VisibleName(dir);
                info.HasSave = File.Exists(save);
                var stamp = Stamp(dir, ProfileFiles);
                if (!profileCache.TryGetValue(dir, out var cached) || cached.Stamp != stamp)
                {
                    cached = (stamp, SnapshotStore.FilesHash(dir, allowEmpty: true), info.HasSave && SaveInspection.Inspect(File.ReadAllText(save)) == SaveHealth.Damaged);
                    profileCache[dir] = cached;
                }
                info.DiskHash = cached.Digest;
                info.ReadError = cached.Error;
                if (info.ReadError || !info.HasSave) continue;
                info.Disk = store.ReadNode(save);
                info.CurrentRun = info.Disk.Seed?.ToString(CultureInfo.InvariantCulture) ?? "";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RewindException)
            {
                info.ReadError = true;
            }
        }
        rows.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

        var counts = rows.GroupBy(row => row.Display, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var shortName = row.Name["profile_".Length..];
            if (counts[row.Display] > 1 && shortName != row.Display)
                row.Display = row.Display + " (" + shortName + ")";
        }
        return rows;
    }

    public string VisibleName(string profileDirectory)
    {
        var file = System.IO.Path.Combine(profileDirectory, "profile.lua");
        if (!File.Exists(file)) return System.IO.Path.GetFileName(profileDirectory);
        var text = File.ReadAllText(file);
        var match = Regex.Match(text, "\\[\"visible_name\"\\]\\s*=\\s*\"([^\"]*)\"");
        return match.Success && match.Groups[1].Value.Length > 0
            ? match.Groups[1].Value
            : System.IO.Path.GetFileName(profileDirectory);
    }

    public string LastProfile()
    {
        var settings = System.IO.Path.Combine(paths.SaveRoot, "settings.lua");
        if (!File.Exists(settings)) return "";
        var match = Regex.Match(File.ReadAllText(settings), "\\[\"last_profile\"\\]\\s*=\\s*\"([^\"]*)\"");
        return match.Success ? match.Groups[1].Value : "";
    }

    public void SetLastProfile(string profileName)
    {
        if (!RewindPaths.IsProfile(profileName))
            throw new RewindException("E_PROFILE", "That profile name cannot be written to settings");

        var settings = System.IO.Path.Combine(paths.SaveRoot, "settings.lua");
        if (!File.Exists(settings)) throw new RewindException("E_SETTINGS", "settings.lua is missing");

        var shortName = profileName["profile_".Length..];
        var pattern = new Regex("\\[\"last_profile\"\\]\\s*=\\s*\"[^\"]*\"");
        var replacement = "[\"last_profile\"] = \"" + shortName + "\"";
        using var update = new FileUpdate();

        foreach (var name in new[] { "settings.lua", "settings.lua.backup" })
        {
            var path = System.IO.Path.Combine(paths.SaveRoot, name);
            if (!File.Exists(path)) continue;
            var text = File.ReadAllText(path);
            var match = pattern.Match(text);
            if (!match.Success) throw new RewindException("E_SETTINGS", "settings.lua has no last_profile: " + path);
            var updated = text[..match.Index] + replacement + text[(match.Index + match.Length)..];
            update.Stage(path, temp => File.WriteAllText(temp, updated));
        }
        update.Commit();
    }

    /// <summary>Replace one file in one step, so the game never sees it missing.</summary>
    public static void CopyAtomic(string source, string destination)
    {
        using var update = new FileUpdate();
        update.Stage(destination, temp => File.Copy(source, temp));
        update.Commit();
    }
}
