using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Rewind;

namespace Rewind.Desktop;

public sealed partial class RewindSurface
{
    readonly HashSet<string> collapsed = new(StringComparer.Ordinal);
    bool searching, pinnedOnly, draftCapture, warnedClose, fromSettings;
    int? island;
    int draftDays, settingsScroll;
    string query = "";
    string? closeToken;
    SnapshotRow? target;
    Page confirmOrigin;
    RestoreReview? review;
    SnapshotRow? LiveTarget => (ask == Ask.Undo ? world.Backups : rows).Find(r => r.Path == target?.Path && r.Id == target?.Id);
    bool NeedsReview => page == Page.Confirm && ask is Ask.Back or Ask.Undo &&
        (world.SaveRootMissing || review == null || Active?.DiskHash != review.DiskHash ||
        LiveTarget is not { IsRecycled: false } live || live.FilesHash != review.SourceHash ||
        live.Health != review.Health || profile != target?.Profile || world.GameRunning && !warnedClose);
    RestoreOutcome? outcome;
    Bitmap? picture;
    ProfileInfo? Active => world.Profiles.Find(p => p.Name == profile);
    SnapshotRow? UndoRow => world.Backups.Find(b => b.Path == outcome?.BackupPath && b.Profile == profile);

    public bool AutoCapture { get; private set; } = true;
    public int RetentionDays { get; private set; }
    public bool SearchVisible => searching && page == Page.Main;
    public Box SearchBox => new(Pad, bodyTop - 42, 230, 34);
    public string SearchHint => T("search");
    public string Query
    {
        get => query;
        set
        {
            if (query == value) return;
            query = value;
            collapsed.Clear();
            ResetList();
        }
    }

    public event Action<bool>? ChooseFolder;

    string T(string key, params object[] args) => Strings.T(lang, key, args);
    static string Value(int? v) => v?.ToString(CultureInfo.InvariantCulture) ?? "—";
    static string Join(params string[] fields) => string.Join("  ·  ", fields.Where(f => !string.IsNullOrWhiteSpace(f)));
    string Health(SnapshotRow r) => T(r.Health switch
    {
        SaveHealth.Normal => "normal",
        SaveHealth.Unverified => "unknown",
        _ => "damaged"
    });
    static Color HealthColor(SnapshotRow r) => r.Health switch
    {
        SaveHealth.Normal => Skin.Accent,
        SaveHealth.Unverified => Skin.Warm,
        _ => Skin.DangerSoft
    };

    void BeginSearch()
    {
        searching = true;
        Build();
        InvalidateVisual();
        NoteOpened?.Invoke();
    }

    public void EndSearch()
    {
        searching = pinnedOnly = false;
        island = null;
        query = "";
        ResetList();
    }

    void LayoutFilters()
    {
        var box = SearchBox;
        AddRound(null, box, Skin.Field, 9, false);
        AddStroke(null, box, Skin.Line, 9, false);
        AddButton("kept", T("pins"), new Box(box.Right + 6, box.Y, 80, 34), pinnedOnly ? 1 : 0);
        AddButton("islands", island.HasValue ? T("island", island.Value + 1) : T("islands"),
            new Box(box.Right + 92, box.Y, 110, 34), island.HasValue ? 1 : 0);
    }

    int LayoutPreferences(int y, int w, int x, int cw)
    {
        var half = (cw - 8) / 2;
        void Option(string title, string id, string label, int top, bool on = false)
        {
            AddText(null, T(title), fonts.Body, Skin.Paper, new Box(x, top, cw - 134, 32), true, false);
            AddButton(id, label, new Box(x + cw - 120, top, 120, 32), on ? 1 : 0);
        }
        void Pair(string left, string a, string right, string b, int top)
        {
            AddButton(left, T(a), new Box(x, top, half, 34), 0);
            AddButton(right, T(b), new Box(x + half + 8, top, half, 34), 0);
        }
        y = AddSection(T("record"), y, x, cw);
        var policy = T("policy");
        int h = MeasureHeight(policy, fonts.Meta, cw);
        AddCard(y, w, 142 + h);
        Option("auto", "auto", T(draftCapture ? "on" : "off"), y + 10, draftCapture);
        Option("retention", "retention", draftDays == 0 ? T("forever") : T("days", draftDays), y + 50);
        AddText(null, policy, fonts.Meta, Skin.Muted, new Box(x, y + 87, cw, h), true, true);
        Pair("backups", "backups", "trash", "trash", y + 96 + h);
        y = AddSection(T("paths"), y + 160 + h, x, cw);
        AddText(null, T("folder_hint"), fonts.Meta, Skin.Muted, new Box(x, y, cw, 20), true, false);
        y += 26;
        foreach (bool game in new[] { true, false })
        {
            var path = game ? world.GameTarget ?? world.GameRoot : world.SaveRoot;
            var text = string.IsNullOrEmpty(path) ? T("not_detected") : path;
            h = MeasureHeight(text, fonts.Meta, cw);
            AddCard(y, w, 62 + h);
            Option(game ? "game_folder" : "save_path", game ? "choose-game" : "choose-save", T("choose"), y + 9);
            AddText(null, text, fonts.Meta, string.IsNullOrEmpty(path) ? Skin.Warm : Skin.Muted,
                new Box(x, y + 47, cw, h), true, true);
            y += 70 + h;
        }
        if (world.GameTarget != null)
        {
            y = AddSection(T("advanced"), y + 10, x, cw);
            AddCard(y, w, 58);
            Pair("settings-install", "install", "settings-uninstall", "uninstall", y + 12);
            y += 66;
            if (toast is "install_done" or "install_optional" or "install_conflict" or "uninstall_done" or "unchanged")
                y = AddBlock(null, T(toast), fonts.Meta, Skin.Muted, y, w, true) + 8;
        }
        y = AddSection(T("about"), y + 10, x, cw);
        AddCard(y, w, 88);
        Pair("settings-log", "open_log", "settings-data", "open_data", y + 12);
        AddText(null, Join(T("version", RewindInfo.Version), RewindInfo.Author), fonts.Meta,
            Skin.Muted, new Box(x, y + 54, cw, 22), true, false, true);
        return y + 98;
    }

    int LayoutDetails(int w)
    {
        var row = SelectedRow();
        if (row == null) return bodyTop;
        var y = AddBlock(null, Join(ProfileDisplay(), ContextOf(row)), fonts.Row, Skin.Paper, bodyTop + 24, w, true);
        y = AddBlock(null, Join(row.When == DateTime.MinValue ? row.Id : row.When.ToString("G", Strings.Culture(lang)), Moment(row)), fonts.Body, Skin.Muted, y + 10, w, true);
        y = AddBlock(null, Join(Health(row), row.Manual ? T("manual_keep") : "", row.Current ? T("current") : "",
            row.Branch == "" ? "" : T("branch", row.Branch)), fonts.Body, HealthColor(row), y + 8, w, true);
        if (row.Note != "") y = AddBlock(null, row.Note, fonts.Row, Skin.Paper, y + 20, w, true);
        y = AddBlock(null, Join(Meta(row), row.MechHp == null ? "" : T("mech") + " " + Value(row.MechHp)), fonts.Body, Skin.Muted, y + 16, w, true);
        var parent = rows.Find(r => r.Id == row.ParentId && r.Profile == row.Profile);
        if (parent != null)
            y = AddBlock(null, T("parent", Join(WhenText(parent), ContextOf(parent), Moment(parent))), fonts.Meta, Skin.Muted, y + 12, w, true);
        if (row.Health != SaveHealth.Normal)
            y = AddBlock(null, T(row.Health == SaveHealth.Damaged ? "invalid" : row.Rotated ? "rotation" : "unknown_hint"), fonts.Body, HealthColor(row), y + 16, w, true);
        return AddBlock(null, row.Path, fonts.Meta, Skin.Dim, y + 24, w, true);
    }

    int LayoutBackups(int w)
    {
        var y = bodyTop + 10;
        AddText(null, ProfileDisplay(), fonts.Row, Skin.Paper, new Box(Pad + 38, y, w - 76, 32), true, false, true);
        if (world.Profiles.Count > 1)
        {
            AddIconButton("profile-prev", IconKind.Left, new Box(Pad, y, 32, 32), hover == "profile-prev");
            AddIconButton("profile-next", IconKind.Right, new Box(Pad + w - 32, y, 32, 32), hover == "profile-next");
        }
        y += 38;
        y = AddBlock(null, T("backup_hint", RewindInfo.BackupKeep), fonts.Body, Skin.Muted, y + 6, w, true) + 14;
        var backups = world.Backups.Where(b => b.Profile == profile).ToList();
        if (backups.Count == 0) return AddCenterBlock(T("empty_other"), fonts.Row, Skin.Muted, y + 66, w);
        foreach (var row in backups)
        {
            bool damaged = row.Health == SaveHealth.Damaged;
            var id = "backup:" + row.Id;
            AddRound(id, new Box(Pad, y, w, 66), hover == id ? Skin.Hover : Skin.Surface, 9, true);
            AddText(null, row.When.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), fonts.Row, Skin.Paper,
                new Box(Pad + 14, y + 7, w - 150, 24), true, false);
            AddText(null, Health(row), fonts.Meta, HealthColor(row), new Box(w - 98, y + 7, 92, 24), true, false, true);
            AddText(null, damaged ? T("invalid") : row.NoActiveRun ? T("empty_backup") : Join(ContextOf(row), Moment(row), Meta(row)), fonts.Meta, Skin.Muted,
                new Box(Pad + 14, y + 33, w - 44, 24), true, false);
            AddIcon(null, damaged ? IconKind.Warning : IconKind.Right, new Box(w - 14, y + 22, 20, 20), Skin.Muted);
            y += 74;
        }
        return y;
    }

    int LayoutConfirm(int w, int width)
    {
        var row = target!;
        bool remove = ask is Ask.Delete or Ask.Purge;
        if (NeedsReview)
        {
            var top = AddBlock(null, T("profile_id", row.Profile), fonts.Row, Skin.Paper, bodyTop + 24, w, true);
            return AddBlock(null, T(world.SaveRootMissing ? "bad_root" : "changed"), fonts.Body, Skin.Warm, top + 14, w, true);
        }
        var heading = T(closeToken != null ? "force" : remove ? "delete_ask" : ask == Ask.Undo ? "undo" : "back_ask");
        var y = AddBlock(null, heading, fonts.Title, remove || closeToken != null ? Skin.DangerSoft : Skin.Paper, bodyTop + 12, w, true);
        y = AddBlock(null, Join(ProfileDisplay(), ContextOf(row), row.When == DateTime.MinValue ? row.Id : row.When.ToString("G", Strings.Culture(lang))), fonts.Meta, Skin.Muted, y + 8, w, true) + 6;
        AddText(null, row.NoActiveRun ? T("no_run") : remove ? Moment(row) : Join(Moment(row), row.Note), fonts.Row, Skin.Paper, new Box(Pad, y, w, 26), true, false);
        y += 36;
        if (remove)
        {
            if (row.Note.Length > 0) y = AddBlock(null, row.Note, fonts.Body, Skin.Paper, y, w, true) + 6;
            y = AddBlock(null, row.Id, fonts.Meta, Skin.Muted, y, w, true);
            return AddBlock(null, T(ask == Ask.Purge ? "purge_q" : "trash_q"), fonts.Body,
                ask == Ask.Purge ? Skin.DangerSoft : Skin.Muted, y + 14, w, true);
        }
        if (closeToken != null)
        {
            y = AddBlock(null, T("force_hint"), fonts.Body, Skin.DangerSoft, y + 8, w, true) + 10;
            if (row.NoActiveRun || row.Health == SaveHealth.Unverified)
                y = AddBlock(null, T(row.NoActiveRun ? "empty_backup" : row.Rotated ? "rotation" : "unknown_hint"), fonts.Body, Skin.Warm, y, w, true);
            return y;
        }

        y = AddBlock(null, T("destination", Path.Combine(world.SaveRoot, row.Profile)), fonts.Meta, Skin.Muted, y, w, true) + 10;
        var disk = Active?.Disk;
        AddCard(y, w, 158);
        y += 6;
        void Line(string title, string a, string b, bool header = false)
        {
            AddText(null, title, fonts.Small, Skin.Muted, new Box(Pad + 16, y, 110, 29), true, false);
            AddText(null, a, header ? fonts.Small : fonts.Body, Skin.Muted, new Box(Pad + 124, y, 142, 29), true, false, true);
            AddText(null, b, header ? fonts.Small : fonts.Row, header || a != b ? Skin.Accent : Skin.Paper,
                new Box(Pad + 272, y, 146, 29), true, false, true);
            y += 29;
        }
        Line("", T("current"), T("target"), true);
        AddFill(null, new Box(Pad + 14, y, w - 28, 1), Skin.Line, true);
        Line(T("island_name"), Value(disk?.Island + 1), Value(row.Island + 1));
        Line(T("round"), Value(disk?.Turn), Value(row.Turn));
        Line(T("power"), Value(disk?.Network) + " / " + Value(disk?.NetworkMax), Value(row.Network) + " / " + Value(row.NetworkMax));
        Line(T("mech"), Value(disk?.MechHp), Value(row.MechHp));
        y += 20;
        if (row.NoActiveRun) y = AddBlock(null, T("empty_backup"), fonts.Body, Skin.DangerSoft, y, w, true) + 6;
        else if (row.Health == SaveHealth.Unverified) y = AddBlock(null, T(row.Rotated ? "rotation" : "unknown_hint"), fonts.Body, Skin.Warm, y, w, true) + 6;
        if (Active?.ReadError == true) y = AddBlock(null, T("disk_error"), fonts.Body, Skin.Warm, y, w, true) + 6;
        if (world.GameRunning) y = AddBlock(null, T("close_warning"), fonts.Body, Skin.Warm, y, w, true) + 6;
        y = AddBlock(null, T("restore_hint"), fonts.Body, Skin.Muted, y, w, true) + 12;
        if (picture != null)
        {
            var scale = Math.Min(w / picture.Size.Width, 156 / picture.Size.Height);
            int pw = (int)(picture.Size.Width * scale), ph = (int)(picture.Size.Height * scale);
            hot.Add(new Hot { Kind = "picture", Box = new Box((width - pw) / 2, y, pw, ph) });
            y += ph;
        }
        return y;
    }

    int LayoutResult(int w)
    {
        var result = outcome!;
        var y = AddCenterBlock(ProfileDisplay(), fonts.Title, Skin.Paper, bodyTop + 84, w);
        y = AddCenterBlock(Join(ContextOf(target!), Moment(target!)), fonts.Row, Skin.Accent, y + 12, w);
        y = AddCenterBlock(Join(target!.NoActiveRun ? T("no_run_result") : "", !result.ProfileSelected ? T("no_profile") : target.NoActiveRun ? "" : T(result.LaunchRequested ? "launched" : "no_launch")),
            fonts.Body, Skin.Paper, y + 28, w - 24);
        var backupTime = UndoRow?.When.ToString("G", Strings.Culture(lang)) ?? Path.GetFileName(result.BackupPath);
        y = AddCenterBlock(result.BackupPath == null ? T("backup_none") : T("backup_ok", backupTime ?? "—"),
            fonts.Meta, Skin.Muted, y + 24, w);
        if (result.BackupPath != null && UndoRow is null or { Health: SaveHealth.Damaged })
            y = AddCenterBlock(T("undo_na"), fonts.Meta, Skin.Warm, y + 8, w);
        return y;
    }

    public void ReleasePicture()
    {
        picture?.Dispose();
        picture = null;
    }

    void OpenAsk(Ask which, SnapshotRow? backup = null)
    {
        var row = backup ?? SelectedRow();
        if (row == null) return;
        if (which == Ask.Back && row.IsRecycled) { ShowPage(Page.Details); return; }
        if (which is Ask.Back or Ask.Undo && row.Health == SaveHealth.Damaged)
        {
            if (which != Ask.Undo) ShowPage(Page.Details);
            else OpenWithShell(row.Path);
            return;
        }
        if (page != Page.Confirm) confirmOrigin = page;
        review = new RestoreReview(row.FilesHash, row.Health, Active?.DiskHash ?? "");
        warnedClose = world.GameRunning;
        target = row;
        ask = which == Ask.Delete && row.IsRecycled ? Ask.Purge : which;
        closeToken = null;
        ReleasePicture();
        if (which == Ask.Back && row.Path.Length > 0)
        {
            var file = Path.Combine(row.Path, "screen.png");
            try
            {
                if (File.Exists(file) && new FileInfo(file) is { LinkTarget: null, Length: < 32000000 })
                {
                    using var input = File.OpenRead(file);
                    picture = Bitmap.DecodeToWidth(input, 720);
                }
            }
            catch (Exception ex) { Log.Warn("Preview: " + ex.Message, "window"); }
        }
        ShowPage(Page.Confirm);
    }

    void ShowPage(Page next)
    {
        page = next;
        hover = "";
        scroll = 0;
        HoverRowChanged?.Invoke(null);
        InvalidateVisual();
    }

    void RecoverRow(SnapshotRow row)
    {
        if (session == null) return;
        RunAction(() => { session.Recover(row.Path); session.Sync(); }, () =>
        {
            EndSearch();
            scope = Filtered(Scope.Run).Any(r => r.Id == row.Id) ? Scope.Run : Scope.Earlier;
            collapsed.Remove(Timeline.BattleKey(row));
            selected = row.Id;
            Build();
            EnsureSelectedVisible();
        });
    }

    void Confirm()
    {
        if (target is not { } row || session == null || page != Page.Confirm) return;
        if (NeedsReview) { InvalidateVisual(); return; }
        var action = ask;
        var token = closeToken;
        var approved = review;
        bool allowClose = warnedClose || token != null;
        ReleasePicture();
        if (action is Ask.Delete or Ask.Purge)
        {
            RunAction(() =>
            {
                if (action == Ask.Purge) session.Purge(row.Path);
                else session.Delete(row.Path);
                session.Sync();
            }, () => { ask = Ask.None; ClosePage(); });
            return;
        }
        if (row.Health == SaveHealth.Damaged || row.IsRecycled || row.Profile != profile) { ClosePage(); return; }
        RestoreOutcome? result = null;
        RunAction(() =>
        {
            result = session.Restore(row.Path, row.Profile, action == Ask.Undo, token, allowClose, approved);
            session.Sync();
        }, () =>
        {
            outcome = result;
            fromSettings = false;
            RestoreTheme();
            closeToken = null;
            scope = Scope.Run;
            EndSearch();
            collapsed.Clear();
            ShowPage(Page.Result);
        });
    }

    public void FolderChosen(bool game, string path)
    {
        if (session == null || busy) return;
        RunAction(() => { session.SelectFolder(game, path); session.Sync(); }, () =>
        {
            if (!game)
            {
                if (!HasProfile(profile)) profile = PickProfile(world);
                scope = Scope.Run;
                collapsed.Clear();
                EndSearch();
            }
            if (page == Page.Settings) InvalidateVisual();
        });
    }

    bool ExtraClick(string id)
    {
        if (id.StartsWith("fold:", StringComparison.Ordinal))
        {
            if (!collapsed.Add(id[5..])) collapsed.Remove(id[5..]);
            if (SelectedRow() == null) selected = "";
            InvalidateVisual();
            return true;
        }
        if (id.StartsWith("backup:", StringComparison.Ordinal))
        {
            var row = world.Backups.Find(b => b.Profile == profile && b.Id == id[7..]);
            if (row != null) OpenAsk(Ask.Undo, row);
            return true;
        }
        switch (id)
        {
            case "review":
                if (world.SaveRootMissing)
                {
                    ClosePage();
                    ChooseFolder?.Invoke(false);
                }
                else if (LiveTarget is { IsRecycled: false, Health: not SaveHealth.Damaged } current && current.Profile == profile)
                    OpenAsk(ask, current);
                else ClosePage();
                break;
            case "search": if (searching) EndSearch(); else BeginSearch(); break;
            case "clear": EndSearch(); break;
            case "kept": pinnedOnly = !pinnedOnly; collapsed.Clear(); ResetList(); break;
            case "islands":
                island = rows.Where(r => r.Profile == profile && r.Island > (island ?? -1)).Min(r => r.Island);
                collapsed.Clear();
                ResetList();
                break;
            case "more": ShowPage(Page.Details); break;
            case "folder": if (SelectedRow() is { } row) OpenWithShell(row.Path); break;
            case "recover": if (SelectedRow() is { IsRecycled: true } step) RecoverRow(step); break;
            case "undo": if (UndoRow is { } backup) OpenAsk(Ask.Undo, backup); break;
            case "auto": draftCapture = !draftCapture; break;
            case "retention": draftDays = draftDays switch { 0 => 30, 30 => 90, _ => 0 }; break;
            case "backups": settingsScroll = scroll; fromSettings = true; ShowPage(Page.Backups); break;
            case "backup-dir":
                if (session != null) OpenWithShell(session.Paths.BackupRoot);
                break;
            case "trash": ClosePage(); EndSearch(); scope = Scope.Aside; break;
            case "choose-game":
            case "choose-save":
                ChooseFolder?.Invoke(id == "choose-game");
                break;
            default: return false;
        }
        InvalidateVisual();
        return true;
    }
}
