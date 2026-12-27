namespace Rewind;

/// <summary>Stage changes beside their targets. Undo completed replacements if a later one fails.</summary>
internal sealed class FileUpdate : IDisposable
{
    readonly List<(string Path, string? Temp, string? Original)> changes = new();
    bool rollbackFailed;

    public void Stage(string path, Action<string>? write)
    {
        if (Directory.Exists(path) || new FileInfo(path).LinkTarget != null)
            throw new IOException("Expected a regular file: " + path);

        var prefix = path + ".rewind-" + Guid.NewGuid().ToString("N");
        var temp = write == null ? null : prefix + ".new";
        var original = File.Exists(path) ? prefix + ".old" : null;
        changes.Add((path, temp, original));
        if (original != null) File.Copy(path, original);
        if (temp != null) write!(temp);
    }

    public void Commit()
    {
        var completed = 0;
        try
        {
            foreach (var (path, temp, _) in changes)
            {
                if (temp == null) File.Delete(path);
                else File.Move(temp, path, true);
                completed++;
            }
        }
        catch
        {
            for (var i = completed - 1; i >= 0; i--)
            {
                var (path, _, original) = changes[i];
                try
                {
                    if (original == null) File.Delete(path);
                    else File.Move(original, path, true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    rollbackFailed = true;
                    Log.Error($"Rollback failed for {path}, original at {original}: {ex.Message}", "save");
                }
            }
            throw;
        }
    }

    public static void WriteText(string path, string text)
    {
        using var update = new FileUpdate();
        update.Stage(path, temp => File.WriteAllText(temp, text));
        update.Commit();
    }

    public void Dispose()
    {
        foreach (var (_, temp, original) in changes)
        {
            Clean(temp);
            if (!rollbackFailed) Clean(original);
        }
    }

    static void Clean(string? path)
    {
        if (path == null) return;
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("Could not remove temporary file: " + ex.Message, "save");
        }
    }
}
