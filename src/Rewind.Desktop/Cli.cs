using System.Text.Json;

namespace Rewind.Desktop;

/// <summary>Everything the program does without a window.</summary>
public static class Cli
{
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static int Run(string[] args)
    {
        Options options;
        try
        {
            options = Options.Parse(args);
            return Execute(options);
        }
        catch (RewindException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return ExitCode(ex.Code);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Unexpected error: " + ex.Message);
            Log.Error("Command line failed: " + ex, "cli");
            return 1;
        }
    }

    static int Execute(Options options)
    {
        switch (options.Command)
        {
            case "help":
                Usage();
                return 0;
            case "version":
                Console.WriteLine(RewindInfo.Name + " " + RewindInfo.Version);
                return 0;
            case "self-test":
                return SelfTest();
        }

        var paths = RewindPaths.Create(options.SaveDir, options.DataDir);
        paths.EnsureDirectories();
        Log.Open(paths.DataRoot);
        using var writer = new Mutex(true, Program.MutexName(paths.DataRoot), out var first);
        if (!first && options.Command is "capture" or "watch" or "restore" or "install" or "uninstall")
            throw new RewindException("E_BUSY", "Close the Rewind window or other writer first.");
        if (options.Game != null) GameService.Require(options.Game);

        switch (options.Command)
        {
            case "paths": return PrintPaths(paths, options.Game);
            case "install": return Install(paths, options);
            case "uninstall": return Uninstall(paths, options);
            case "capture": return Capture(paths, options);
            case "verify": return Verify(paths, options);
            case "list": return List(paths, options);
            case "restore": return Restore(paths, options);
            case "watch": return Watch(paths, options);
            default:
                Usage();
                return 1;
        }
    }

    static int PrintPaths(RewindPaths paths, string? gameHint)
    {
        Console.WriteLine("data     " + paths.DataRoot);
        Console.WriteLine("saves    " + paths.SaveRoot + (Directory.Exists(paths.SaveRoot) ? "" : "  (not found)"));
        Console.WriteLine("steps    " + paths.SnapshotRoot);
        Console.WriteLine("backups  " + paths.BackupRoot);
        Console.WriteLine("log      " + paths.LogPath);

        var game = GameService.Find(paths, gameHint);
        Console.WriteLine("game     " + (game == null ? "(not found)" : game.IsBundle ? game.Target : game.Root));
        return 0;
    }

    static int Install(RewindPaths paths, Options options)
    {
        var game = GameService.Find(paths, options.Game);
        if (game == null)
        {
            Console.Error.WriteLine("The game was not found. Pass --game with the folder that holds Into the Breach.");
            return 3;
        }

        var result = InstallService.Install(paths, game, options.Force);
        switch (result.Code)
        {
            case "installed":
                Console.WriteLine("Installed into " + result.ModsDirectory);
                return 0;
            case "no_scripts":
                Console.WriteLine("No mod loader in this copy of the game; nothing was written.");
                Console.WriteLine("The window still works: it only reads the save files.");
                return 0;
            case "conflict":
                Console.Error.WriteLine("Existing loader or mod files differ. No files changed.");
                return 1;
            default:
                Console.WriteLine("Nothing to change.");
                return 0;
        }
    }

    static int Uninstall(RewindPaths paths, Options options)
    {
        var game = GameService.Find(paths, options.Game);
        if (game == null)
        {
            Console.Error.WriteLine("The game was not found. Pass --game with its folder.");
            return 3;
        }

        var result = InstallService.Uninstall(paths, game);
        Console.WriteLine(result.Code == "removed" ? "Removed the mod entry." : "Nothing to remove.");
        return 0;
    }

    static int List(RewindPaths paths, Options options)
    {
        var store = new SnapshotStore(paths);
        var rows = store.List()
            .Where(row => options.All || !row.IsRecycled)
            .Where(row => options.Profile == null || row.Profile == options.Profile)
            .ToList();

        if (options.Json)
        {
            var payload = rows.Select(row => new
            {
                id = row.Id,
                profile = row.Profile,
                label = row.Label,
                note = row.Note,
                captured = row.Captured,
                group = row.Group,
                protect = row.Protect,
                kind = row.Kind,
                island = row.Island,
                turn = row.Turn,
                mark = row.Mark,
                manual = row.Manual,
                rotated = row.Rotated,
                health = row.Health.ToString().ToLowerInvariant(),
                issue = row.Issue,
                parent = row.ParentId,
                branch = row.Branch,
            });
            Console.WriteLine(JsonSerializer.Serialize(payload, Pretty));
            return 0;
        }

        if (rows.Count == 0)
        {
            Console.WriteLine("No steps yet. Play a battle, then look again.");
            return 0;
        }

        foreach (var row in rows)
        {
            var note = row.Note.Length > 0 ? "  \"" + row.Note + "\"" : "";
            var locked = row.Protect ? " *" : "";
            var group = (row.IsRecycled ? "  (trash)" : "") + (row.Health == SaveHealth.Normal ? "" : $"  [{row.Health}]");
            Console.WriteLine($"{row.Id}  {row.Captured}  {row.Label}{locked}{group}{note}");
        }
        return 0;
    }

    static int Capture(RewindPaths paths, Options options)
    {
        var store = new SnapshotStore(paths);
        var profiles = new RestoreService(paths, store).Profiles()
            .Where(info => info.HasSave && (options.Profile == null || info.Name == options.Profile)).ToList();
        if (profiles.Count == 0) throw new RewindException("E_NOT_FOUND", "No matching saveData.lua");
        if (profiles.Count > 1) throw new RewindException("E_USAGE", "Several saves found. Pass --profile profile_<name>.");
        var profile = profiles[0];
        var result = store.Capture(profile.Path, manual: true);
        var state = result.State.ToString().ToLowerInvariant();
        var id = result.Path == null ? null : Path.GetRelativePath(paths.SnapshotRoot, result.Path).Replace('\\', '/');
        Console.WriteLine(options.Json
            ? JsonSerializer.Serialize(new { profile = profile.Name, state, id })
            : state + "  " + (id ?? profile.Name));
        return 0;
    }

    static int Verify(RewindPaths paths, Options options)
    {
        var service = new RestoreService(paths, new SnapshotStore(paths));
        var issues = new List<object>();
        var count = 0;
        foreach (var profile in new DirectoryInfo(paths.SnapshotRoot).EnumerateDirectories("profile_*"))
        {
            if (options.Profile != null && profile.Name != options.Profile) continue;
            if (profile.LinkTarget != null)
            {
                issues.Add(new { id = profile.Name, error = "Unexpected profile link" });
                continue;
            }
            foreach (var step in profile.EnumerateDirectories())
            {
                count++;
                try
                {
                    if (service.Verify(step.FullName) == SaveHealth.Unverified)
                        issues.Add(new { id = profile.Name + "/" + step.Name, error = "Unverified format, rotated save or missing file checksums" });
                }
                catch (Exception ex) when (ex is RewindException or IOException or UnauthorizedAccessException)
                {
                    issues.Add(new { id = profile.Name + "/" + step.Name, error = ex.Message });
                }
            }
        }
        if (options.Json) Console.WriteLine(JsonSerializer.Serialize(new { count, issues }, Pretty));
        else
        {
            Console.WriteLine($"Checked {count} steps, {issues.Count} issues.");
            foreach (var issue in issues) Console.WriteLine(issue);
        }
        return issues.Count == 0 ? 0 : 1;
    }

    static int Restore(RewindPaths paths, Options options)
    {
        if (string.IsNullOrEmpty(options.Target))
            throw new RewindException("E_USAGE", "--restore needs a step id, as printed by --list");

        if (GameService.IsRunning())
        {
            Console.Error.WriteLine("The game is running. Quit it first, then restore.");
            return 2;
        }

        var store = new SnapshotStore(paths);
        var row = store.List().FirstOrDefault(item => item.Id == options.Target.Replace('\\', '/'))
                  ?? throw new RewindException("E_NOT_FOUND", "No step with id " + options.Target);

        if (row.IsRecycled) throw new RewindException("E_SNAPSHOT_TRASH", "Recover this step from Trash first");
        if (row.Health == SaveHealth.Unverified && !options.Force)
            throw new RewindException("E_SNAPSHOT_UNKNOWN", "Unverified format. Review the save before using --force.");
        var service = new RestoreService(paths, store);
        var disk = service.Profiles().Find(p => p.Name == row.Profile);
        var review = new RestoreReview(row.FilesHash, row.Health, disk?.DiskHash ?? "");
        service.Preflight(row.Path, row.Profile, false, review);
        if (!service.WaitForProfile(row.Profile)) throw new RewindException("E_SAVE_UNSTABLE", "Current save is changing");
        var message = service.Restore(row.Path, review);
        Console.WriteLine(message.Length > 0 ? message : "Restored " + row.Label);
        return 0;
    }

    static int Watch(RewindPaths paths, Options options)
    {
        using var session = new AppSession(paths);
        session.Initialize();
        session.Configure(true, UiState.Load(paths.UiStatePath).RetentionDays);

        Console.WriteLine(options.Json ? JsonSerializer.Serialize(new { watching = paths.SaveRoot })
            : "Watching " + paths.SaveRoot + ". Press Ctrl+C to stop.");

        (int Count, string? Id, string? Captured, string Error)? last = null;
        var deadline = options.Seconds > 0 ? DateTime.UtcNow.AddSeconds(options.Seconds) : DateTime.MaxValue;
        while (DateTime.UtcNow < deadline)
        {
            var state = session.Sync();
            var newest = state.Rows.LastOrDefault();
            var current = (state.Rows.Count, newest?.Id, newest?.Captured, session.LastError);
            if (current != last)
            {
                last = current;
                if (options.Json)
                    Console.WriteLine(JsonSerializer.Serialize(new
                    {
                        count = state.Rows.Count,
                        newest = newest?.Id,
                        captured = newest?.Captured,
                        error = session.LastError,
                    }));
                else if (session.LastError.Length > 0) Console.Error.WriteLine(session.LastError);
                else Console.WriteLine(state.Rows.Count + " steps" + (newest == null ? "" : "; newest " + newest.Label + " " + newest.Id));
            }
            Thread.Sleep(1000);
        }
        return 0;
    }

    static int SelfTest()
    {
        var good = Strings.SelfTest();
        Console.WriteLine(good ? "strings ok" : "strings broken");
        return good ? 0 : 1;
    }

    static int ExitCode(string code) => code switch
    {
        "E_GAME_RUNNING" => 2,
        "E_GAME_MISSING" => 3,
        "E_NOT_FOUND" => 3,
        _ => 1,
    };

    static void Usage()
    {
        Console.WriteLine("""
            rewind — step back in Into the Breach

            Usage:
              rewind                       open the window
              rewind --install             copy the mod entry into the game folder
              rewind --uninstall           take it out again
              rewind --capture             keep the current on-disk save
              rewind --verify              check saved steps without restoring
              rewind --list [--all]        print kept steps
              rewind --restore <id>        put a step back
              rewind --watch [--seconds N] follow the save folder
              rewind --paths               print the folders in use
              rewind --self-test           check the bundled texts
              rewind --version             print the version

            Options:
              --game <dir>       the folder that holds Into the Breach
              --save-dir <dir>   where the game keeps its saves
              --data-dir <dir>   where steps are kept
              --profile <name>   profile_<name> for list, capture or verify
              --json             JSON for list, capture, verify or watch (JSON Lines)
              --force            replace a mod entry or accept an unverified restore
              --seconds <n>      stop watching after n seconds

            Exit codes: 0 done, 1 error, 2 the game is running, 3 not found.
            """);
    }
}
