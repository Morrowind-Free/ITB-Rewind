using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Rewind.Lua;

namespace Rewind;

public enum CaptureState
{
    None,
    Created,
    Same,
    Revived,
}

public sealed class CaptureResult
{
    public CaptureResult(string? path, CaptureState state)
    {
        Path = path;
        State = state;
    }

    public string? Path { get; }

    public CaptureState State { get; }
}

/// <summary>Collecting, listing, deduplicating and pruning the kept steps.</summary>
public sealed class SnapshotStore
{
    readonly RewindPaths paths;
    readonly Dictionary<string, (long Length, long Ticks, string Hash)> hashCache = new(StringComparer.Ordinal);
    readonly Dictionary<string, (long Length, long Ticks, SaveNode Node)> nodeCache = new(StringComparer.Ordinal);
    readonly Dictionary<string, (long Length, long Ticks, ManifestFields Fields)> manifestCache = new(StringComparer.Ordinal);
    readonly Dictionary<string, (long Length, long Ticks, BoardFace Face)> faceCache = new(StringComparer.Ordinal);

    public SnapshotStore(RewindPaths paths)
    {
        this.paths = paths;
        Directory.CreateDirectory(paths.SnapshotRoot);
    }

    public string Root => paths.SnapshotRoot;

    public CaptureResult Capture(string profileDirectory, string? sourcePath = null, bool manual = false)
    {
        var profileName = System.IO.Path.GetFileName(profileDirectory.TrimEnd(
            System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
        if (!RewindPaths.IsProfile(profileName))
            throw new RewindException("E_PROFILE", "Not a profile folder: " + profileName);

        RewindPaths.RejectLink(profileDirectory);
        RewindPaths.RejectLink(paths.SnapshotRoot);
        RewindPaths.RejectLink(Path.Combine(paths.SnapshotRoot, profileName));
        var source = string.IsNullOrEmpty(sourcePath)
            ? System.IO.Path.Combine(profileDirectory, "saveData.lua")
            : sourcePath!;
        RewindPaths.RejectLink(source);
        if (!WaitStable(source))
            throw new RewindException("E_SAVE_UNSTABLE", "Save file did not settle: " + source);

        var health = SaveInspection.Inspect(File.ReadAllText(source));
        if (health == SaveHealth.Damaged)
            throw new RewindException("E_SNAPSHOT_STRUCTURE", "Save data is incomplete");
        var hash = ContentHash(source, refresh: true);
        // A rotated save belongs to an earlier state. Live companions can already belong to another run.
        var rotation = !string.IsNullOrEmpty(sourcePath);
        var exact = FilesHash(profileDirectory, source, rotation);
        var rows = List(includeMarks: false).Where(row => row.Profile == profileName
            && row.Health != SaveHealth.Damaged).ToList();
        foreach (var existing in rows.OrderBy(row => row.IsRecycled))
        {
            if (existing.Rotated != rotation || existing.Hash != hash || existing.FilesHash != exact || FilesHash(existing.Path) != exact) continue;
            if (existing.IsRecycled && existing.RecycleReason == "deleted" && !manual)
                return new CaptureResult(null, CaptureState.Same);

            if (manual && !existing.Manual)
                ManifestFile.SetAssignment(Path.Combine(existing.Path, "manifest.lua"), "origin", LuaText.Quote("manual"));
            if (existing.IsRecycled)
                Recover(existing.Path);
            if (sourcePath == null) Remember(profileName, existing.Id);
            if (!rotation && Math.Abs((DateTime.Now - existing.When).TotalSeconds) <= 20) AddScreen(profileName, existing.Path);
            return new CaptureResult(existing.Path, existing.IsRecycled ? CaptureState.Revived : CaptureState.Same);
        }

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var destination = System.IO.Path.Combine(paths.SnapshotRoot, profileName, stamp);
        var suffix = 1;
        while (Directory.Exists(destination))
        {
            destination = System.IO.Path.Combine(
                paths.SnapshotRoot, profileName, stamp + "-" + suffix.ToString(CultureInfo.InvariantCulture));
            suffix++;
        }
        Directory.CreateDirectory(destination);

        try
        {
            var copy = Path.Combine(destination, "saveData.lua");
            File.Copy(source, copy);

            var profileFile = System.IO.Path.Combine(profileDirectory, "profile.lua");
            if (!rotation && File.Exists(profileFile))
                File.Copy(profileFile, System.IO.Path.Combine(destination, "profile.lua"), true);

            var undo = System.IO.Path.Combine(profileDirectory, "undoSave.lua");
            if (!rotation && File.Exists(undo))
                File.Copy(undo, System.IO.Path.Combine(destination, "undoSave.lua"), true);

            if (FilesHash(destination) != exact || FilesHash(profileDirectory, source, rotation) != exact ||
                ContentHash(copy, refresh: true) != hash)
                throw new RewindException("E_SAVE_UNSTABLE", "Files changed during capture");

            if (SaveInspection.Inspect(File.ReadAllText(copy)) == SaveHealth.Damaged)
                throw new RewindException("E_SNAPSHOT_STRUCTURE", "Save data is incomplete");
            ValidateCompanions(destination);
            var node = ReadNode(copy);
            var run = node.Seed?.ToString(CultureInfo.InvariantCulture) ?? "";
            var previous = sourcePath == null ? Head(profileName) : "";
            var parent = rows.LastOrDefault(row => run.Length > 0 && row.Run == run && row.Id == previous);
            var draft = new ManifestDraft
            {
                GameVersion = GameVersion(),
                Profile = profileName,
                Kind = node.Kind,
                Run = node.Seed?.ToString(CultureInfo.InvariantCulture) ?? "",
                Island = node.Island,
                Region = node.Region,
                Mission = node.Mission,
                Turn = node.Turn,
                Team = node.Team,
                Actions = node.Actions,
                Network = node.Network,
                NetworkMax = node.NetworkMax,
                Damage = node.Damage,
                MechHp = node.MechHp,
                EnemyHp = node.EnemyHp,
                Slot = node.Slot,
                ContentHash = hash,
                FilesHash = exact,
                ParentId = parent?.Id ?? "",
                Origin = rotation ? "rotation" : manual ? "manual" : "auto",
                Label = node.Label,
                CapturedAt = DateTime.Now,
            };
            ManifestFile.Write(System.IO.Path.Combine(destination, "manifest.lua"), draft);

            if (sourcePath == null) Remember(profileName, profileName + "/" + Path.GetFileName(destination));
            if (!rotation) AddScreen(profileName, destination);
            Log.Info("Kept: " + destination, "save");
            return new CaptureResult(destination, CaptureState.Created);
        }
        catch (Exception)
        {
            try
            {
                Directory.Delete(destination, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            throw;
        }
    }

    /// <summary>Every kept step, oldest first.</summary>
    public List<SnapshotRow> List(bool includeMarks = true)
    {
        var rows = new List<SnapshotRow>();
        if (!Directory.Exists(paths.SnapshotRoot)) return rows;
        RewindPaths.RejectLink(paths.SnapshotRoot);

        foreach (var profileDir in SafeDirectories(paths.SnapshotRoot))
        {
            if (!RewindPaths.IsProfile(profileDir.Name)) continue;
            foreach (var snapshotDir in SafeDirectories(profileDir.FullName))
            {
                var manifest = System.IO.Path.Combine(snapshotDir.FullName, "manifest.lua");
                var save = System.IO.Path.Combine(snapshotDir.FullName, "saveData.lua");
                if (!File.Exists(manifest) && !File.Exists(save) && !File.Exists(Path.Combine(snapshotDir.FullName, ".rewind-trash"))) continue;
                var row = new SnapshotRow
                {
                    Id = profileDir.Name + "/" + snapshotDir.Name,
                    Path = snapshotDir.FullName,
                    Profile = profileDir.Name,
                    Captured = snapshotDir.Name,
                    Kind = "manual",
                };
                try
                {
                    RewindPaths.RejectLink(manifest);
                    var fields = ReadManifest(manifest);
                    row.Note = fields.Note;
                    row.Captured = fields.CapturedAt;
                    row.When = SnapshotRow.ParseCaptured(fields.CapturedAt);
                    row.Group = fields.Group;
                    row.Protect = fields.Protect;
                    row.ParentId = fields.ParentId;
                    row.Rotated = fields.Origin == "rotation";
                    row.Manual = fields.Origin == "manual";
                    row.Automatic = fields.Origin == "auto";
                    row.RecycleReason = fields.RecycleReason;
                    row.Run = fields.Run;
                    if (fields.Profile.Length > 0 && fields.Profile != profileDir.Name)
                        throw new RewindException("E_SNAPSHOT_PROFILE", "Incorrect profile");
                    (row.Health, row.FilesHash) = InspectFiles(snapshotDir.FullName, fields);
                    var node = ReadNode(save);
                    row.Label = node.Label;
                    row.Run = node.Seed?.ToString(CultureInfo.InvariantCulture) ?? fields.Run;
                    row.Kind = node.Kind;
                    row.Slot = node.Slot;
                    row.Hash = ContentHash(save);
                    row.Network = node.Network;
                    row.NetworkMax = node.NetworkMax;
                    row.Damage = node.Damage;
                    row.MechHp = node.MechHp;
                    row.EnemyHp = node.EnemyHp;
                    row.Island = node.Island;
                    row.Region = node.Region;
                    row.Mission = node.Mission;
                    row.Turn = node.Turn;
                    row.Name = node.Name;
                    row.Actions = node.Actions;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RewindException)
                {
                    row.Health = SaveHealth.Damaged;
                    row.Issue = ex is RewindException re ? re.Code : "E_SNAPSHOT_INCOMPLETE";
                    row.Label = row.Id;
                }
                if (File.Exists(Path.Combine(row.Path, ".rewind-trash")))
                {
                    row.Group = "recycle";
                    row.RecycleReason = "deleted";
                }
                rows.Add(row);
            }
        }

        // A fixed-size clear makes every subsequent scan cold once a history grows past the cap.
        // Keep current entries, dropping obsolete snapshots and old queue/backup keys in batches.
        if (inspections.Count > rows.Count + 128 || nodeCache.Count > rows.Count + 128 ||
            hashCache.Count > rows.Count + 128 || manifestCache.Count > rows.Count + 128)
        {
            var active = rows.Select(row => row.Path).ToHashSet(StringComparer.Ordinal);
            foreach (var key in inspections.Keys.Where(key => !active.Contains(key)).ToArray()) inspections.Remove(key);
            void Trim<T>(Dictionary<string, T> cache)
            {
                foreach (var key in cache.Keys.Where(key => !active.Contains(Path.GetDirectoryName(key) ?? "")).ToArray())
                    cache.Remove(key);
            }
            Trim(nodeCache);
            Trim(hashCache);
            Trim(manifestCache);
            Trim(faceCache);
        }

        rows.Sort((a, b) =>
        {
            var cmp = string.CompareOrdinal(a.Captured, b.Captured);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.Id, b.Id);
        });

        if (includeMarks)
        {
            var valid = rows.Where(row => row.Health != SaveHealth.Damaged).ToList();
            SnapshotMarks.Apply(valid, ReadFace);
            var branches = Timeline.Branches(valid);
            foreach (var row in valid) row.Branch = branches.GetValueOrDefault(row.Id, "");
        }
        return rows;
    }

    readonly Dictionary<string, (string Signature, SaveHealth Health, string Hash)> inspections = new(StringComparer.Ordinal);

    internal (SaveHealth Health, string Hash) InspectFiles(string directory, ManifestFields fields, bool refresh = false)
    {
        var save = Path.Combine(directory, "saveData.lua");
        var stamp = string.Join("|", SignatureText(save), SignatureText(Path.Combine(directory, "profile.lua")),
            SignatureText(Path.Combine(directory, "undoSave.lua")), fields.ContentHash, fields.FilesHash, fields.Origin);
        if (!refresh && inspections.TryGetValue(directory, out var cached) && cached.Signature == stamp)
            return (cached.Health, cached.Hash);

        if (!File.Exists(save)) throw new RewindException("E_SNAPSHOT_INCOMPLETE", "Missing saveData.lua");
        var filesHash = FilesHash(directory);
        if ((fields.FilesHash.Length > 0 && fields.FilesHash != filesHash)
            || (fields.ContentHash.Length > 0 &&
                !string.Equals(fields.ContentHash, ContentHash(save, refresh: true), StringComparison.OrdinalIgnoreCase)))
            throw new RewindException("E_SNAPSHOT_HASH", "Snapshot files changed or are missing");
        var health = SaveInspection.Inspect(File.ReadAllText(save));
        if (health == SaveHealth.Damaged)
            throw new RewindException("E_SNAPSHOT_STRUCTURE", "Malformed or truncated save");
        ValidateCompanions(directory);
        if (fields.FilesHash.Length == 0 || fields.Origin == "rotation") health = SaveHealth.Unverified;
        inspections[directory] = (stamp, health, filesHash);
        return (health, filesHash);
    }

    internal static void ValidateCompanions(string directory)
    {
        foreach (var name in new[] { "profile.lua", "undoSave.lua" })
        {
            var file = Path.Combine(directory, name);
            if (File.Exists(file) && SaveInspection.Inspect(File.ReadAllText(file)) == SaveHealth.Damaged)
                throw new RewindException("E_SNAPSHOT_STRUCTURE", "Incomplete companion file: " + name);
        }
    }

    internal string Head(string profile)
    {
        var file = Path.Combine(paths.DataRoot, profile + ".head");
        return File.Exists(file) ? File.ReadAllText(file).Trim() : "";
    }

    internal void Remember(string profile, string id)
    {
        try { FileUpdate.WriteText(Path.Combine(paths.DataRoot, profile + ".head"), id); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("Could not remember the timeline position: " + ex.Message, "save");
        }
    }

    /// <summary>Age limits only archive automatic records. No tactical heuristic deletes steps.</summary>
    public int Retention(int days)
    {
        if (days <= 0) return 0;
        var cutoff = DateTime.Now.AddDays(-days);
        var moved = 0;
        foreach (var group in List(false).GroupBy(row => row.Profile))
        {
            var head = Head(group.Key);
            var directory = Path.Combine(paths.SaveRoot, group.Key);
            string diskHash;
            try { diskHash = File.Exists(Path.Combine(directory, "saveData.lua")) ? FilesHash(directory) : ""; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RewindException)
            {
                Log.Warn("Skipped retention for " + group.Key + ": " + ex.Message, "save");
                continue;
            }
            var latest = group.LastOrDefault(row => !row.IsRecycled && row.Health == SaveHealth.Normal);
            foreach (var row in group)
            {
                if (!row.Automatic || row.IsPinned || row.IsRecycled || row.Health != SaveHealth.Normal
                    || row.Id == head || row.FilesHash == diskHash || row == latest || row.When == DateTime.MinValue || row.When >= cutoff) continue;
                ManifestFile.SetPlacement(row.Path, "recycle", "age", "", false);
                moved++;
            }
        }
        return moved;
    }

    public void Trash(string directory)
    {
        paths.SnapshotProfile(directory);
        FileUpdate.WriteText(Path.Combine(directory, ".rewind-trash"), DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
    }

    public void Recover(string directory)
    {
        paths.SnapshotProfile(directory);
        var marker = Path.Combine(directory, ".rewind-trash");
        if (File.Exists(marker))
        {
            File.Delete(marker);
            // Restoring an expired step must not immediately archive it again.
            var recovered = List(false).Find(row => row.Path == directory);
            if (recovered == null || recovered.Health == SaveHealth.Damaged || !recovered.Automatic) return;
        }
        ManifestFile.SetPlacement(directory, "keep", "", "", true);
    }

    public void SetNote(string snapshotDirectory, string? note)
    {
        paths.SnapshotProfile(snapshotDirectory);
        ManifestFile.SetNote(snapshotDirectory, note);
        Log.Info("Note for " + snapshotDirectory + " (" + (note ?? "").Trim().Length + " chars)", "save");
    }

    public void SetProtected(string snapshotDirectory, bool protect)
    {
        paths.SnapshotProfile(snapshotDirectory);
        ManifestFile.SetPlacement(snapshotDirectory, "keep", "", "", protect);
        Log.Info((protect ? "Kept" : "Released") + ": " + snapshotDirectory, "save");
    }

    public void RemoveSnapshot(string snapshotDirectory)
    {
        paths.SnapshotProfile(snapshotDirectory);
        var target = Path.GetFullPath(snapshotDirectory);
        if (!File.Exists(Path.Combine(target, ".rewind-trash")) &&
            (!File.Exists(Path.Combine(target, "manifest.lua")) || ManifestFile.Read(Path.Combine(target, "manifest.lua")).Group != "recycle"))
            throw new RewindException("E_SNAPSHOT_PATH", "Only recycled steps can be erased");
        if (new DirectoryInfo(target).EnumerateFileSystemInfos().Any(item => item is DirectoryInfo || item.LinkTarget != null ||
            item.Name is not ("manifest.lua" or "saveData.lua" or "profile.lua" or "undoSave.lua" or "screen.png" or ".rewind-trash")))
            throw new RewindException("E_SNAPSHOT_PATH", "Snapshot contains unrecognized files");

        Directory.Delete(target, true);
        Log.Info("Deleted snapshot: " + target, "save");
    }

    /// <summary>The files whose change means "the player saved".</summary>
    public List<FileInfo> WatchFiles()
    {
        var files = new List<FileInfo>();
        if (!Directory.Exists(paths.SaveRoot)) return files;
        foreach (var profileDir in SafeDirectories(paths.SaveRoot))
        {
            if (!RewindPaths.IsProfile(profileDir.Name)) continue;
            foreach (var name in new[] { "saveData.lua", "saveData.lua.backup", "undoSave.lua", "profile.lua" })
            {
                var path = System.IO.Path.Combine(profileDir.FullName, name);
                if (File.Exists(path)) files.Add(new FileInfo(path));
            }
        }
        return files;
    }

    public List<string> ReceiveIncoming(string queueDirectory)
    {
        var made = new List<string>();
        if (!Directory.Exists(queueDirectory)) return made;
        RewindPaths.RejectLink(queueDirectory);

        foreach (var file in SafeFiles(queueDirectory, "*.lua"))
        {
            var meta = file.FullName + ".profile";
            if (!File.Exists(meta)) continue;
            try
            {
                RewindPaths.RejectLink(meta);
                RewindPaths.RejectLink(file.FullName);
                var profileName = File.ReadAllText(meta).Trim();
                if (!RewindPaths.IsProfile(profileName)) continue;
                var profileDir = Path.Combine(paths.SaveRoot, profileName);
                if (!Directory.Exists(profileDir)) continue;
                var result = Capture(profileDir, file.FullName);
                if (result.State is CaptureState.Created or CaptureState.Revived && result.Path != null) made.Add(result.Path);
                TryDelete(file.FullName);
                TryDelete(meta);
            }
            catch (RewindException ex) when (ex.Code == "E_SNAPSHOT_STRUCTURE")
            {
                // A completed queue file is immutable. Keep the evidence without retrying it every second.
                try { File.Move(file.FullName, file.FullName + ".incomplete"); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                Log.Warn("Incomplete queued save: " + file.Name, "save");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RewindException)
            {
                Log.Warn("Queued save pending: " + file.FullName + " " + ex.Message, "save");
            }
        }
        return made;
    }

    public string GameVersion()
    {
        var log = System.IO.Path.Combine(paths.SaveRoot, "log.txt");
        if (!File.Exists(log)) return "unknown";
        string text;
        try
        {
            using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            text = reader.ReadToEnd();
        }
        catch (IOException)
        {
            return "unknown";
        }
        catch (UnauthorizedAccessException)
        {
            return "unknown";
        }
        var match = Regex.Match(text, "Into the Breach:\\s*([0-9]+(?:\\.[0-9]+)*)");
        return match.Success ? match.Groups[1].Value : "unknown";
    }

    // Length-independent, ordered digests. The absence of an optional file is significant.
    internal static string FilesHash(string directory, string? source = null, bool rotation = false, bool allowEmpty = false)
    {
        using var combined = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in new[] { "saveData.lua", "profile.lua", "undoSave.lua" })
        {
            if (rotation && name != "saveData.lua")
            {
                combined.AppendData([0]);
                continue;
            }
            var path = name == "saveData.lua" && source != null ? source : Path.Combine(directory, name);
            RewindPaths.RejectLink(path);
            if (Directory.Exists(path) || (!allowEmpty && File.Exists(path) && new FileInfo(path).Length == 0))
                throw new RewindException("E_SNAPSHOT_INCOMPLETE", "Invalid file: " + name);
            if (!File.Exists(path))
            {
                combined.AppendData([0]);
                continue;
            }
            using var stream = File.OpenRead(path);
            combined.AppendData([1]);
            combined.AppendData(SHA256.HashData(stream));
        }
        return Convert.ToHexString(combined.GetHashAndReset());
    }

    public string ContentHash(string savePath, bool refresh = false)
    {
        var (length, ticks) = Signature(savePath);
        var key = savePath;
        if (!refresh && hashCache.TryGetValue(key, out var cached) && cached.Length == length && cached.Ticks == ticks)
            return cached.Hash;

        var raw = File.ReadAllText(savePath);
        string text;
        try
        {
            text = LuaCanon.Canonical(raw);
        }
        catch (Exception ex)
        {
            Log.Warn("Could not normalise " + savePath + ", comparing the whole file: " + ex.Message, "save");
            text = raw;
        }

        var bytes = Encoding.UTF8.GetBytes(text);
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        hashCache[key] = (length, ticks, hash);
        return hash;
    }

    public SaveNode ReadNode(string savePath)
    {
        var (length, ticks) = Signature(savePath);
        if (nodeCache.TryGetValue(savePath, out var cached) && cached.Length == length && cached.Ticks == ticks)
            return cached.Node;

        var node = SaveNode.Read(savePath);
        nodeCache[savePath] = (length, ticks, node);
        return node;
    }

    public ManifestFields ReadManifest(string manifestPath)
    {
        var (length, ticks) = Signature(manifestPath);
        if (manifestCache.TryGetValue(manifestPath, out var cached) && cached.Length == length && cached.Ticks == ticks)
            return cached.Fields;

        var fields = ManifestFile.Read(manifestPath);
        manifestCache[manifestPath] = (length, ticks, fields);
        return fields;
    }

    BoardFace ReadFace(string snapshotDirectory)
    {
        var save = System.IO.Path.Combine(snapshotDirectory, "saveData.lua");
        var (length, ticks) = Signature(save);
        if (faceCache.TryGetValue(save, out var cached) && cached.Length == length && cached.Ticks == ticks)
            return cached.Face;

        var face = BoardFace.Read(save);
        faceCache[save] = (length, ticks, face);
        return face;
    }

    public static (long Length, long Ticks) Signature(string path)
    {
        var info = new FileInfo(path);
        return info.Exists ? (info.Length, info.LastWriteTimeUtc.Ticks) : (0, 0);
    }

    public static string SignatureText(string path)
    {
        var (length, ticks) = Signature(path);
        return length.ToString(CultureInfo.InvariantCulture) + ":" + ticks.ToString(CultureInfo.InvariantCulture);
    }

    public static bool WaitStable(string path, int attempts = 25)
    {
        (long Length, long Ticks) previous = default;
        for (var i = 0; i < attempts; i++)
        {
            if (!File.Exists(path)) return false;
            var current = Signature(path);
            if (current.Length > 0 && current == previous)
            {
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    return true;
                }
                catch (IOException)
                {
                    // The game still holds the file.
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            previous = current;
            Thread.Sleep(100);
        }
        return false;
    }

    /// <summary>
    /// Gives a picture to snapshots that are still fresh but arrived without one, using the frame
    /// the desktop window keeps from the game. No-op when there is no recent frame.
    /// </summary>
    public void AttachScreens(string profileName)
    {
        if (!RewindPaths.IsProfile(profileName)) return;
        var source = Path.Combine(paths.ScreenCacheRoot, profileName + ".png");
        if (!File.Exists(source)) return;
        var frameTime = File.GetLastWriteTimeUtc(source);
        if ((DateTime.UtcNow - frameTime).TotalSeconds is < -2 or > 20) return;

        // A late frame belongs only to the latest step for this profile.
        var profile = Path.Combine(paths.SnapshotRoot, profileName);
        if (!Directory.Exists(profile) || new DirectoryInfo(profile).LinkTarget != null) return;
        var latest = SafeDirectories(profile)
            .Where(dir => File.Exists(Path.Combine(dir.FullName, "manifest.lua")))
            .OrderByDescending(dir => dir.Name[..Math.Min(15, dir.Name.Length)], StringComparer.Ordinal)
            .ThenByDescending(dir => dir.Name.Length)
            .ThenByDescending(dir => dir.Name, StringComparer.Ordinal)
            .FirstOrDefault();
        if (latest == null) return;
        try
        {
            var fields = ReadManifest(Path.Combine(latest.FullName, "manifest.lua"));
            var when = SnapshotRow.ParseCaptured(fields.CapturedAt);
            if (fields.Origin == "rotation" || fields.Group == "recycle" || File.Exists(Path.Combine(latest.FullName, ".rewind-trash"))
                || fields.Profile != profileName || when == DateTime.MinValue
                || Math.Abs((frameTime - when.ToUniversalTime()).TotalSeconds) > 20) return;
            AddScreen(profileName, latest.FullName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RewindException)
        {
            Log.Warn("Could not attach a picture: " + ex.Message, "save");
        }
    }

    void AddScreen(string profileName, string snapshotDirectory)
    {
        var destination = System.IO.Path.Combine(snapshotDirectory, "screen.png");
        if (File.Exists(destination)) return;
        var source = System.IO.Path.Combine(paths.ScreenCacheRoot, profileName + ".png");
        if (!File.Exists(source)) return;

        var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(source);
        if (age.TotalSeconds < -2 || age.TotalSeconds > 20) return;
        try
        {
            RewindPaths.RejectLink(source);
            RewindPaths.RejectLink(destination);
            File.Copy(source, destination, false);
            Log.Info("Screen: " + profileName, "save");
        }
        catch (Exception ex)
        {
            Log.Error("Screen was not stored: " + ex.Message, "save");
        }
    }

    static IEnumerable<DirectoryInfo> SafeDirectories(string path)
    {
        try
        {
            return new DirectoryInfo(path).EnumerateDirectories().Where(dir => dir.LinkTarget == null).ToList();
        }
        catch (IOException)
        {
            return Array.Empty<DirectoryInfo>();
        }
        catch (UnauthorizedAccessException)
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
        catch (IOException)
        {
            return Array.Empty<FileInfo>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<FileInfo>();
        }
    }

    static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
