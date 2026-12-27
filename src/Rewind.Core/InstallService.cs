namespace Rewind;

public sealed class InstallResult
{
    /// <summary>installed, no_scripts, conflict, unchanged.</summary>
    public string Code = "";

    public string? ModsDirectory;

    public bool LoaderDetected;

    public bool ScriptsFound;
}

/// <summary>Copying the Lua entry into a game folder, and taking it out again.</summary>
public static class InstallService
{
    /// <summary>
    /// Writes nothing when the copy of the game has no <c>scripts/modloader.lua</c>. The window
    /// still works without the entry, it only misses the debug log lines from inside the game.
    /// </summary>
    public static InstallResult Install(RewindPaths paths, GameInstall game, bool force = false)
    {
        var scriptsRoot = FindScriptsRoot(game);
        if (scriptsRoot == null)
        {
            Log.Warn("No scripts/modloader.lua under " + game.Root + "; Lua entry not installed", "install");
            return new InstallResult { Code = "no_scripts", ScriptsFound = false };
        }

        var scripts = Path.Combine(scriptsRoot, "scripts");
        var mods = Path.Combine(scriptsRoot, "mods", RewindInfo.ModId);
        var loader = Path.Combine(scripts, "modloader.lua");
        var loaderDetected = File.Exists(Path.Combine(scripts, "mod_loader", "mod_loader.lua"));
        CheckFolders(scriptsRoot, mods);
        var entry = File.Exists(loader) ? File.ReadAllText(loader) : "";
        var foreign = !loaderDetected && entry.Trim().Length > 0 && Norm(entry) != Norm(Stub);
        var version = Path.Combine(mods, "VERSION");
        var identified = File.Exists(version) && Version.TryParse(File.ReadAllText(version).Trim(), out _);
        bool Modified(string path, string content) => File.Exists(path) &&
            (!identified || Norm(File.ReadAllText(path)) != Norm(content));

        if ((foreign && (!force || File.Exists(loader + ".rewind-backup")))
            || File.Exists(version) && !identified
            || Modified(Path.Combine(mods, "scripts", "init.lua"), ModPayload.InitLua)
            || Modified(Path.Combine(mods, "game", "log.lua"), ModPayload.LogLua))
        {
            Log.Error("Existing loader or mod files differ. No files changed", "install");
            return new InstallResult
            {
                Code = "conflict",
                ScriptsFound = true,
                LoaderDetected = loaderDetected,
                ModsDirectory = mods,
            };
        }

        Directory.CreateDirectory(Path.Combine(mods, "scripts"));
        Directory.CreateDirectory(Path.Combine(mods, "game"));
        using var update = new FileUpdate();
        update.Stage(Path.Combine(mods, "scripts", "init.lua"), temp => File.WriteAllText(temp, ModPayload.InitLua));
        update.Stage(Path.Combine(mods, "game", "log.lua"), temp => File.WriteAllText(temp, ModPayload.LogLua));
        update.Stage(Path.Combine(mods, "VERSION"), temp => File.WriteAllText(temp, RewindInfo.Version + "\n"));
        if (!loaderDetected)
        {
            if (foreign) update.Stage(loader + ".rewind-backup", temp => File.Copy(loader, temp));
            update.Stage(loader, temp => File.WriteAllText(temp, Stub));
        }
        update.Commit();

        GameService.RememberRoot(paths, game.IsBundle ? game.Target : game.Root);
        Log.Info("Installed " + mods + (loaderDetected ? " (mod loader detected)" : ""), "install");

        return new InstallResult
        {
            Code = "installed",
            ScriptsFound = true,
            LoaderDetected = loaderDetected,
            ModsDirectory = mods,
        };
    }

    public static InstallResult Uninstall(RewindPaths paths, GameInstall game)
    {
        var result = new InstallResult { Code = "unchanged", ScriptsFound = false };
        var scriptsRoot = FindScriptsRoot(game);
        if (scriptsRoot == null) return result;

        result.ScriptsFound = true;
        var scripts = Path.Combine(scriptsRoot, "scripts");
        var mods = Path.Combine(scriptsRoot, "mods", RewindInfo.ModId);
        var loader = Path.Combine(scripts, "modloader.lua");
        var loaderDetected = File.Exists(Path.Combine(scripts, "mod_loader", "mod_loader.lua"));
        result.LoaderDetected = loaderDetected;

        CheckFolders(scriptsRoot, mods);
        result.ModsDirectory = mods;
        using (var update = new FileUpdate())
        {
            var backup = loader + ".rewind-backup";
            if (!loaderDetected && File.Exists(loader) && Norm(File.ReadAllText(loader)) == Norm(Stub))
            {
                if (File.Exists(backup))
                {
                    update.Stage(loader, temp => File.Copy(backup, temp));
                    update.Stage(backup, null);
                }
                else update.Stage(loader, temp => File.WriteAllText(temp, ""));
                result.Code = "removed";
            }

            // Only remove the payload we installed. Preserve local files and modified scripts.
            var version = Path.Combine(mods, "VERSION");
            if (File.Exists(version) && Version.TryParse(File.ReadAllText(version).Trim(), out _))
            {
                foreach (var (path, content) in new[]
                {
                (Path.Combine(mods, "scripts", "init.lua"), ModPayload.InitLua),
                (Path.Combine(mods, "game", "log.lua"), ModPayload.LogLua),
            })
                {
                    if (File.Exists(path) && Norm(File.ReadAllText(path)) == Norm(content)) update.Stage(path, null);
                }
                update.Stage(version, null);
                result.Code = "removed";
            }
            update.Commit();
        }
        foreach (var directory in new[] { Path.Combine(mods, "scripts"), Path.Combine(mods, "game"), mods })
        {
            if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
        }
        return result;
    }

    /// <summary>The folder that owns <c>scripts/</c>: the game folder on Windows, the data folder in a macOS bundle.</summary>
    public static string? FindScriptsRoot(GameInstall game)
    {
        foreach (var candidate in Candidates(game))
        {
            if (File.Exists(Path.Combine(candidate, "scripts", "modloader.lua"))) return candidate;
        }
        return null;
    }

    static IEnumerable<string> Candidates(GameInstall game)
    {
        if (!game.IsBundle)
        {
            yield return game.Root;
            yield break;
        }

        var app = game.Target;
        foreach (var relative in new[]
                 {
                     Path.Combine("Contents", "Resources", "Data", "StreamingAssets"),
                     Path.Combine("Contents", "Resources", "Data"),
                     Path.Combine("Contents", "Resources"),
                     Path.Combine("Contents", "MacOS"),
                 })
        {
            yield return Path.Combine(app, relative);
        }
    }

    static void CheckFolders(string root, string mods)
    {
        RewindPaths.RejectLink(Path.Combine(root, "scripts"));
        RewindPaths.RejectLink(Path.Combine(root, "mods"));
        RewindPaths.RejectLink(mods);
        RewindPaths.RejectLink(Path.Combine(mods, "game"));
        RewindPaths.RejectLink(Path.Combine(mods, "scripts"));
        RewindPaths.RejectLink(Path.Combine(root, "scripts", "modloader.lua"));
        RewindPaths.RejectLink(Path.Combine(root, "scripts", "modloader.lua.rewind-backup"));
        RewindPaths.RejectLink(Path.Combine(mods, "VERSION"));
        RewindPaths.RejectLink(Path.Combine(mods, "scripts", "init.lua"));
        RewindPaths.RejectLink(Path.Combine(mods, "game", "log.lua"));
    }

    static string Norm(string text) => text.Replace("\r\n", "\n").Trim();

    /// <summary>
    /// The entry the game loads when no mod loader is present. It finds the mod next to itself,
    /// so a portable install works from any drive, and reports load failures to the log.
    /// </summary>
    public const string Stub = """
-- Rewind
local entry = "mods/rewind/scripts/init.lua"
local info = debug.getinfo(1, "S")
local src = info and info.source or ""
if src:sub(1, 1) == "@" then src = src:sub(2) end
src = src:gsub("\\", "/")
local scriptsDir = src:match("^(.*)/[^/]+$")
if scriptsDir then
    local gameDir = scriptsDir:match("^(.*)/scripts$")
    if gameDir and gameDir ~= "" then
        entry = gameDir .. "/mods/rewind/scripts/init.lua"
    end
end
local function dataRoot()
    local env = os.getenv
    if env("REWIND_DATA_DIR") and env("REWIND_DATA_DIR") ~= "" then return env("REWIND_DATA_DIR") end
    if package.config:sub(1, 1) == "\\" then
        return (env("LOCALAPPDATA") or env("USERPROFILE") or ".") .. "\\ITB-Rewind"
    end
    local home = env("HOME") or "."
    local mac = io.open(home .. "/Library/Application Support", "r")
    if mac then mac:close() return home .. "/Library/Application Support/ITB-Rewind" end
    local xdg = env("XDG_DATA_HOME")
    if xdg and xdg ~= "" then return xdg .. "/ITB-Rewind" end
    return home .. "/.local/share/ITB-Rewind"
end
local function note(message)
    if type(LOG) == "function" then LOG("Rewind " .. message) end
    local root = entry:match("^(.*)/scripts/init%.lua$")
    if not root then return end
    local loaded, logger = pcall(dofile, root .. "/game/log.lua")
    if not loaded or type(logger) ~= "table" or type(logger.write) ~= "function" then return end
    pcall(logger.write, dataRoot(), "ERROR", "lua", message)
end
local chunk, err = loadfile(entry)
if not chunk then
    note("load failed: " .. tostring(err))
else
    local ok, mod = xpcall(chunk, debug.traceback)
    if not ok then
        note("init failed: " .. tostring(mod))
    elseif type(mod) == "table" and type(mod.load) == "function" then
        local ran, runErr = xpcall(function() mod:load() end, debug.traceback)
        if not ran then note("load failed: " .. tostring(runErr)) end
    end
end
""";
}
