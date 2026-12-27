using System.Reflection;
using Avalonia;
using Rewind;
using Rewind.Desktop;

AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
var temp = Directory.CreateTempSubdirectory("rewind-ui-test-");
try
{
    var paths = new RewindPaths(Path.Combine(temp.FullName, "data"), Path.Combine(temp.FullName, "saves"));
    var dir = Directory.CreateDirectory(Path.Combine(paths.SaveRoot, "profile_Test")).FullName;
    File.WriteAllText(Path.Combine(paths.SaveRoot, "settings.lua"), "settings = { [\"last_profile\"] = \"Test\" }");
    File.WriteAllText(Path.Combine(dir, "profile.lua"), "profile = {}");
    static string Body(int seed) => "GameData = { [\"seed\"] = " + seed + " }\nRegionData = { [\"island\"] = 0 }";
    var main = Path.Combine(dir, "saveData.lua");
    File.WriteAllText(main, Body(10));
    var host = new GameHost(() => false, (_, _) => null,
        (_, _) => throw new InvalidOperationException("Unexpected exit"),
        (_, _) => throw new InvalidOperationException("Unexpected launch"));
    using var session = new AppSession(paths, host);
    session.Initialize();
    var point = session.Capture("profile_Test").Path!;
    File.WriteAllText(main, Body(20) + "  ");
    session.Sync();
    if (session.GameTarget != null || session.State.Rows.Count != 2) throw new InvalidOperationException("fixture setup");
    var ui = new RewindSurface();
    ui.Attach(session);
    ui.Measure(new Size(464, 664));
    ui.Arrange(new Rect(0, 0, 464, 664));
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    void Call(string name, params object[] args) => typeof(RewindSurface).GetMethod(name, flags)!.Invoke(ui, args);
    string Page() => typeof(RewindSurface).GetField("page", flags)!.GetValue(ui)!.ToString()!;
    void Expect(string page)
    {
        var start = DateTime.UtcNow;
        while (ui.IsBusy && (DateTime.UtcNow - start).TotalSeconds < 30)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }
        Call("Build");
        if (ui.IsBusy || Page() != page) throw new InvalidOperationException($"Wanted {page}, got {Page()}");
    }
    void Click(string id, string page)
    {
        Call("Click", id);
        Expect(page);
    }
    Expect("Main");
    Click("tab-1", "Main");
    Call("MoveSelection", 1);
    Click("back", "Confirm");
    File.WriteAllText(main, Body(30) + "\n");
    ui.Apply(session.Sync());
    Expect("Confirm");
    Click("confirm-ok", "Confirm");
    if (File.ReadAllText(main) != Body(30) + "\n") throw new InvalidOperationException("Stale confirmation accepted");
    Click("review", "Confirm");
    Click("confirm-ok", "Result");
    if (File.ReadAllText(main) != Body(10)) throw new InvalidOperationException("Incorrect restore");
    Click("undo", "Confirm");
    Click("confirm-ok", "Result");
    if (File.ReadAllText(main) != Body(30) + "\n") throw new InvalidOperationException("Incorrect undo");
    Click("nav-back", "Main");
    Click("tab-1", "Main");
    Call("MoveSelection", 100);
    Click("more", "Details");
    Click("delete", "Confirm");
    Click("confirm-ok", "Main");
    if (!session.State.Rows.Single(r => r.Path == point).IsRecycled) throw new InvalidOperationException("Missing trash");
    Click("tab-2", "Main");
    Call("MoveSelection", 1);
    Click("recover", "Main");
    if (session.State.Rows.Any(r => r.IsRecycled)) throw new InvalidOperationException("Recovery failed");
    Click("search", "Main");
    ui.Query = "absent";
    Call("MoveSelection", 1);
    Click("back", "Main");
    Click("clear", "Main");
    Click("gear", "Settings");
    Click("retention", "Settings");
    Click("backups", "Backups");
    Click("nav-back", "Settings");
    Click("settings-cancel", "Main");
    if (ui.RetentionDays != 0) throw new InvalidOperationException("Cancel applied retention");
    Click("gear", "Settings");
    Click("auto", "Settings");
    Click("retention", "Settings");
    Click("settings-apply", "Main");
    var settings = UiState.Load(paths.UiStatePath);
    if (settings.AutoCapture || settings.RetentionDays != 30) throw new InvalidOperationException("Preference save failed");
    Console.WriteLine("Offscreen workflow passed: compare, restore, undo, trash, recover, backup history, settings cancel/apply");
}
finally
{
    if (temp.Parent?.FullName == Path.TrimEndingDirectorySeparator(Path.GetTempPath()) && temp.Name.StartsWith("rewind-ui-test-", StringComparison.Ordinal))
        temp.Delete(true);
}
