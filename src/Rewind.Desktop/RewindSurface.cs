using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Rewind;

namespace Rewind.Desktop;

/// <summary>
/// The whole window: a fixed design canvas that is scaled to the window size, laid out and
/// painted every time something changes. No controls are used inside, except the note field.
/// </summary>
public sealed partial class RewindSurface : Control
{
    public const int BaseWidth = 464;
    public const int BaseHeight = 664;

    const int Pad = 16;
    const int HeaderH = 58;
    const int MetaH = 26;
    const int TabsH = 46;
    const int FooterH = 66;
    const int RowH = 64;
    const int CardRadius = 10;

    enum Page
    {
        Main,
        Confirm,
        Note,
        Settings,
        Details, Backups, Result,
        Error,
    }

    enum Ask
    {
        None,
        Back,
        Delete, Purge, Undo,
    }

    enum Scope
    {
        Run,
        Earlier,
        Aside,
    }

    sealed class Hot
    {
        public string? Id;
        public string Kind = "";
        public string Text = "";
        public UiFont? Font;
        public Color Color;
        public Box Box;
        public bool Body;
        public bool Wrap;
        public bool Center;
        public Color Back;
        public int Radius;
        public int Variant;
        public double Value;
        public IconKind Icon;
        public bool Enabled = true;
    }

    readonly List<Hot> hot = new();
    readonly Dictionary<string, int> rowTop = new(StringComparer.Ordinal);
    readonly Dictionary<string, int> rowBottom = new(StringComparer.Ordinal);

    Page page = Page.Main;
    Ask ask = Ask.None;
    Scope scope = Scope.Run;

    WorldState world = new();
    List<SnapshotRow> rows = new();
    FontSet fonts = new("en");
    string lang = "en";
    string profile = "";
    string selected = "";
    string hover = "";
    string lastNotice = "";
    string toast = "";
    DateTime toastUntil = DateTime.MinValue;
    string errorText = "";
    string noteDraft = "";
    string noteOriginal = "";
    bool busy;
    bool loaded;
    bool draggingSlider;
    string draggingId = "";
    string pressId = "";
    DateTime lastClickAt = DateTime.MinValue;
    string lastClickId = "";

    int scroll;
    int bodyTop;
    int bodyHeight;
    int footerTop;
    int contentHeight;

    double opacity = 1;
    double draftOpacity = 1;
    double userScale = 1;
    double draftScale = 1;
    double layoutUnit = 1;
    bool dark;
    bool draftDark;
    bool draftScreenshots;
    public bool Screenshots { get; set; }

    AppSession? session;

    public RewindSurface()
    {
        Focusable = true;
        ClipToBounds = true;
    }

    /// <summary>Raised when the window should resize to <c>Base * unit</c>, or re-apply opacity.</summary>
    public event Action? AppearanceChanged;

    /// <summary>Raised after the light or dark palette was put into use.</summary>
    public event Action? ThemeChanged;

    /// <summary>Raised when the pointer rests on a row that has a picture.</summary>
    public event Action<SnapshotRow?>? HoverRowChanged;

    /// <summary>Raised when the note page opens, so the host can show its text box.</summary>
    public event Action? NoteOpened;

    public bool NoteVisible => page == Page.Note;

    public Box NoteBox => noteField;

    public string NoteDraft
    {
        get => noteDraft;
        set => noteDraft = value ?? "";
    }

    public string SaveFolder => session?.SaveFolder ?? "";

    public string DataFolder => session?.DataFolder ?? "";

    public string? GameTarget => session?.GameTarget;

    public string Language => lang;

    /// <summary>The family the current language draws with, so the note field can match it.</summary>
    public string UiFontFamily => fonts.Family;

    double maxUnit = 2;
    public double Unit => Math.Min(maxUnit, Math.Clamp(layoutUnit * userScale, 0.62, 2.0));
    public double UserScale => userScale;
    public double SavedOpacity => opacity;
    public bool IsBusy => busy;
    bool CanCapture => world.Profiles.Any(info => info.Name == profile && info.HasSave);

    public double EffectiveOpacity => page == Page.Settings ? draftOpacity : opacity;

    public bool Dark => dark;

    Box noteField;

    public void Attach(AppSession app)
    {
        session = app;
        var prefs = UiState.Load(app.Paths.UiStatePath);
        AutoCapture = prefs.AutoCapture;
        RetentionDays = prefs.RetentionDays;
        var state = app.State;
        Apply(state);
        InvalidateVisual();
    }

    public void SetInitialAppearance(double scale, double darkness)
    {
        userScale = Math.Clamp(scale, 0.85, 1.35);
        opacity = Math.Clamp(darkness, 0.4, 1.0);
        draftScale = userScale;
        draftOpacity = opacity;
    }

    public void SetInitialTheme(bool useDark)
    {
        dark = useDark;
        draftDark = useDark;
        Skin.Use(useDark ? Skin.Dark : Skin.Light);
    }

    public void CommitNote() => PostNote();

    public void CancelNote()
    {
        ClosePage();
    }


    public void SetLayoutUnit(double unit, double limit)
    {
        if (Math.Abs(unit - layoutUnit) < 0.001 && Math.Abs(limit - maxUnit) < 0.001) return;
        layoutUnit = unit;
        maxUnit = limit;
        InvalidateVisual();
    }

    public void Apply(WorldState state)
    {
        var first = !loaded;
        world = state;
        rows = state.Rows;
        loaded = true;

        if (first || !HasProfile(profile)) profile = PickProfile(state);
        if (page == Page.Note && selected.Length > 0 && rows.Find(r => r.Id == selected && r.Profile == profile) is { IsRecycled: false } editing)
        {
            // Keep the editor attached to the same record if a new run starts in the background.
            scope = RunFor(profile) is { Length: > 0 } run && editing.Run != run ? Scope.Earlier : Scope.Run;
        }
        if (selected.Length > 0 && SelectedRow() == null)
        {
            selected = "";
            if (page is Page.Note or Page.Details) ClosePage();
        }
        if (!string.IsNullOrEmpty(state.Language) && state.Language != lang) SetLanguage(state.Language);

        if (state.Notice.Length > 0 && state.Notice != lastNotice)
        {
            lastNotice = state.Notice;
            ShowToast(state.Notice, state.NoticeCount);
        }
        else if (state.Notice.Length == 0)
        {
            lastNotice = "";
        }

        InvalidateVisual();
    }

    public void SetLanguage(string language)
    {
        if (language == lang) return;
        lang = language;
        fonts = new FontSet(language);
        AppearanceChanged?.Invoke();
        InvalidateVisual();
    }

    void ShowToast(string notice, int count)
    {
        switch (notice)
        {
            case "saved":
                toast = "saved";
                toastUntil = DateTime.UtcNow.AddSeconds(4.5);
                break;
            case "stopped":
                toast = "";
                break;
            case "error":
                toast = "";
                break;
            default:
                toast = notice;
                toastUntil = DateTime.UtcNow.AddSeconds(4.5);
                break;
        }
        if (toast.Length > 0) InvalidateVisual();
    }

    public void Tick()
    {
        if (toast.Length > 0 && DateTime.UtcNow > toastUntil)
        {
            toast = "";
            InvalidateVisual();
        }
    }

    // ---------------------------------------------------------------- layout

    void Build()
    {
        hot.Clear();
        rowTop.Clear();
        rowBottom.Clear();

        var w = BaseWidth;
        var h = BaseHeight;
        bodyTop = HeaderH + (page == Page.Main ? MetaH + TabsH + (searching ? 44 : 0) : 2);
        footerTop = h - FooterH;
        bodyHeight = Math.Max(80, footerTop - bodyTop - 8);
        var textW = Math.Max(80, w - Pad * 2);

        LayoutHeader(w);
        if (page == Page.Main)
        {
            LayoutMeta(w);
            LayoutTabs(w);
            if (searching) LayoutFilters();
        }

        var bodyStart = hot.Count;
        int y;
        if (page == Page.Settings) y = LayoutSettings(textW);
        else if (page == Page.Confirm) y = LayoutConfirm(textW, w);
        else if (page == Page.Details) y = LayoutDetails(textW);
        else if (page == Page.Backups) y = LayoutBackups(textW);
        else if (page == Page.Result) y = LayoutResult(textW);
        else if (page == Page.Note) y = LayoutNote(textW);
        else if (page == Page.Error) y = LayoutError(bodyTop, textW, w);
        else y = LayoutMain(bodyTop, textW, w);

        // Header and footer stay fixed. All content, including icons and buttons, scrolls together.
        for (var i = bodyStart; i < hot.Count; i++) hot[i].Body = true;
        contentHeight = Math.Max(0, y - bodyTop + 8);
        LayoutFooter(w);
        ClampScroll();
    }

    string TitleFor()
    {
        return page switch
        {
            Page.Details => T("details"),
            Page.Backups => T("backups"),
            Page.Result => T("restored"),
            Page.Settings => Strings.T(lang, "settings"),
            Page.Confirm => Strings.T(lang, "confirm"),
            Page.Note => Strings.T(lang, "note"),
            Page.Error => Strings.T(lang, "error_title"),
            _ => Strings.T(lang, "history"),
        };
    }

    void LayoutHeader(int w)
    {
        var titleX = Pad;
        AddFill("head", new Box(0, 0, Math.Max(40, w - 132), HeaderH), Colors.Transparent, false);

        if (page == Page.Main)
        {
            AddRound(null, new Box(Pad, 16, 26, 26), Skin.Alpha(Skin.Accent, 34), 8, false);
            AddIcon(null, IconKind.History, new Box(Pad, 16, 26, 26), Skin.Accent);
            titleX = Pad + 36;
        }
        else
        {
            AddIconButton("nav-back", IconKind.Back, new Box(Pad - 7, 14, 30, 30), hover == "nav-back");
            titleX = Pad + 25;
        }

        var capture = page == Page.Main && CanCapture;
        var titleEnd = w - (capture ? 260 : 132);
        AddText(null, TitleFor(), fonts.Title, Skin.Paper, new Box(titleX, 10, titleEnd - titleX, 38), false, false);
        if (capture) AddButton("capture", Strings.T(lang, "capture"), new Box(w - 250, 14, 118, 30), 0);
        if (page == Page.Main) AddIconButton("search", IconKind.Search, new Box(w - 128, 13, 32, 32), hover == "search" || searching);
        if (page == Page.Main) AddIconButton("gear", IconKind.Settings, new Box(w - 88, 13, 32, 32), hover == "gear");
        AddIconButton("close", IconKind.Close, new Box(w - 50, 13, 32, 32), hover == "close");
    }

    void LayoutMeta(int w)
    {
        var y = HeaderH;
        var name = ProfileDisplay();
        if (name.Length == 0) name = "—";

        var status = StatusText(out var statusColor);
        var statusW = status.Length > 0 ? Measure(status, fonts.Meta) + 2 : 0;

        var x = Pad;
        var multi = world.Profiles.Count > 1;
        if (multi)
        {
            AddIconButton("profile-prev", IconKind.Left, new Box(x, y + 3, 20, 20), hover == "profile-prev");
            x += 22;
        }

        AddIcon(null, IconKind.Person, new Box(x, y, 16, MetaH), Skin.Dim);
        x += 18;
        var limit = w - Pad - statusW - x - 16;
        var nameW = Math.Min(Measure(name, fonts.Meta) + 2, Math.Max(40, limit));
        AddText(null, name, fonts.Meta, Skin.Muted, new Box(x, y, nameW, MetaH), false, false);
        x += nameW + 2;
        if (multi) AddIconButton("profile-next", IconKind.Right, new Box(x, y + 3, 20, 20), hover == "profile-next");

        if (status.Length == 0) return;
        var tx = w - Pad - statusW;
        if (tx - 12 < x + 6) return;
        AddRound(null, new Box(tx - 12, y + MetaH / 2 - 3, 6, 6), Skin.Alpha(statusColor, 235), 3, false);
        AddText(null, status, fonts.Meta, statusColor, new Box(tx, y, statusW, MetaH), false, false);
    }

    void LayoutTabs(int w)
    {
        var y = HeaderH + MetaH;
        var trackX = Pad;
        var trackW = w - Pad * 2;
        const int trackH = 36;
        var trackY = y + 3;
        AddRound(null, new Box(trackX, trackY, trackW, trackH), Skin.Alpha(Skin.Field, 255), 10, false);
        AddStroke(null, new Box(trackX, trackY, trackW, trackH), Skin.LineSoft, 10, false);

        var segW = (trackW - 16) / 3;
        var scopes = new[] { Scope.Run, Scope.Earlier, Scope.Aside };
        var keys = new[] { "this_run", "earlier_run", "trash" };

        for (var i = 0; i < scopes.Length; i++)
        {
            var id = "tab-" + i.ToString(CultureInfo.InvariantCulture);
            var active = scope == scopes[i];
            var count = Count(scopes[i]);
            var box = new Box(trackX + 4 + i * (segW + 4), trackY + 4, segW, trackH - 8);
            if (active) AddRound(id, box, Skin.Selection, 7, false);
            else AddFill(id, box, hover == id ? Skin.Hover : Colors.Transparent, false);

            var color = active ? Skin.Paper : (count > 0 ? Skin.Muted : Skin.Dim);
            var label = Strings.T(lang, keys[i]);
            var badge = count > 0 ? count.ToString(CultureInfo.InvariantCulture) : "";
            var badgeW = badge.Length > 0 ? Measure(badge, fonts.Meta) + 6 : 0;
            var labelW = Math.Min(box.W - badgeW - 8, Measure(label, fonts.Small) + 2);
            var gx = box.X + Math.Max(4, (box.W - labelW - badgeW) / 2);
            AddText(null, label, fonts.Small, color, new Box(gx, box.Y, labelW, box.H), false, false);
            if (badge.Length > 0)
            {
                AddText(null, badge, fonts.Meta, active ? Skin.Accent : Skin.Dim,
                    new Box(gx + labelW, box.Y, badgeW, box.H), false, false, true);
            }
        }
    }

    int LayoutMain(int y, int textW, int width)
    {
        if (!loaded) return AddCenterBlock(Strings.T(lang, "loading"), fonts.Body, Skin.Muted, y + 30, textW);

        if (world.SaveRootMissing && scope == Scope.Run)
        {
            y = AddCenterBlock(T("save_missing"), fonts.Title, Skin.Paper, y + 24, textW) + 8;
            y = AddCenterBlock(T("save_missing_hint"), fonts.Body, Skin.Muted, y, textW) + 6;
            y = AddCenterBlock(world.SaveRoot, fonts.Meta, Skin.Dim, y, textW) + 12;
            AddButton("choose-save", T("choose_save"), new Box(132, y, 200, 36), 1);
            y += 50;
        }

        var groups = Groups().ToList();
        if (groups.Count == 0) return world.SaveRootMissing && scope == Scope.Run ? y : AddEmpty(textW, width);
        if (scope == Scope.Aside) y = AddBlock(null, T("trash_hint"), fonts.Meta, Skin.Muted, y + 4, textW, true) + 6;
        if (Active?.ReadError == true) y = AddBlock(null, T("disk_error"), fonts.Meta, Skin.Warm, y + 4, textW, true) + 6;
        foreach (var group in groups)
        {
            var row = group.First();
            if (row.IsOnDisk)
            {
                var id = "fold:" + group.Key;
                var folded = collapsed.Contains(group.Key);
                if (hover == id) AddRound(null, new Box(Pad, y, textW, 30), Skin.Hover, 6, true);
                AddFill(id, new Box(Pad, y, textW, 30), Colors.Transparent, true);
                AddIcon(null, folded ? IconKind.Right : IconKind.Down, new Box(Pad, y + 6, 18, 18), Skin.Muted);
                AddText(null, ContextOf(row) is { Length: > 0 } title ? title : row.Mission,
                    fonts.Small, Skin.Muted, new Box(Pad + 24, y, textW - 80, 30), true, false);
                AddText(null, group.Count().ToString(CultureInfo.InvariantCulture), fonts.Meta, Skin.Muted,
                    new Box(width - Pad - 44, y, 44, 30), true, false, true);
                y += 32;
                if (folded) continue;
            }
            foreach (var step in group)
            {
                if (y + RowH >= bodyTop + scroll - 2 * RowH && y <= footerTop + scroll + 2 * RowH)
                    y = AddRow(step, y, width);
                else
                {
                    rowTop[step.Id] = y;
                    rowBottom[step.Id] = y + RowH;
                    y += RowH;
                }
            }
        }
        return y;
    }

    int AddEmpty(int textW, int width)
    {
        var run = scope == Scope.Run;
        var filtered = searching && RowsFor(scope).Count > 0;
        var title = T(filtered ? "no_match" : run ? "empty_title" : "empty_other");
        var body = filtered ? "" : !run ? T(scope == Scope.Aside ? "trash_hint" : "empty_earlier")
            : Active?.ReadError == true ? T("disk_error") : T(AutoCapture ? "empty_auto" : "empty_paused");
        var bodyW = textW - 38;
        var bodyH = body.Length > 0 ? MeasureHeight(body, fonts.Body, bodyW) : 0;
        var button = filtered || (run && !world.GameRunning);
        var blockH = 68 + 36 + (bodyH > 0 ? bodyH + 22 : 0) + (button ? 54 : 0);
        var top = bodyTop + Math.Max(8, (bodyHeight - blockH) / 2);
        var cx = width / 2;

        AddRound(null, new Box(cx - 28, top, 56, 56), Skin.Alpha(Skin.Accent, 22), 28, false);
        AddIcon(null, IconKind.History, new Box(cx - 28, top + 6, 56, 44), Skin.Accent, 2.2);
        top += 68;
        AddText(null, title, fonts.Title, Skin.Paper, new Box(Pad, top, textW, 32), false, false, true);
        top += 46;

        if (body.Length > 0)
        {
            AddText(null, body, fonts.Body, Skin.Muted, new Box((width - bodyW) / 2, top, bodyW, bodyH), false, true, true);
            top += bodyH + 14;
        }
        if (button)
        {
            const int bw = 168;
            AddButton(filtered ? "clear" : world.GameTarget == null ? "choose-game" : "open-game",
                T(filtered ? "clear_filter" : world.GameTarget == null ? "choose_game" : "open_game"), new Box(cx - bw / 2, top + 6, bw, 38), 1);
            top += 54;
        }
        return top;
    }

    int AddRow(SnapshotRow row, int y, int width)
    {
        var id = "h:" + row.Id;
        var on = selected == row.Id;
        var tone = row.Health != SaveHealth.Normal ? HealthColor(row) : row.Current || row.Manual || on ? Skin.Accent : Skin.Dim;
        var box = new Box(Pad - 4, y, width - (Pad - 4) * 2, RowH - 4);
        AddRound(id, box, on ? Skin.Selection : hover == id ? Skin.Hover : Colors.Transparent, 9, true);
        AddFill(null, new Box(Pad + 8, y, 1, RowH), Skin.Line, true);
        AddRound(null, new Box(Pad + 5, y + 15, 7, 7), tone, 4, true);
        if (row.Current) AddStroke(null, new Box(Pad + 2, y + 12, 13, 13), tone, 7, true);

        int x = Pad + 24, right = width - Pad - 8;
        var time = WhenText(row);
        int timeW = Math.Min(136, Measure(time, fonts.Meta) + 4);
        var text = row.Note.Length > 0 ? row.Note : row.Health == SaveHealth.Damaged ? row.Id : Moment(row);
        if (!row.IsOnDisk && row.Note.Length == 0 && row.Name.Length > 0) text += " · " + row.Name;
        var label = row.Health != SaveHealth.Normal ? Health(row) : Join(row.Current ? T("current") : "", row.Manual ? T("manual_keep") : "");
        if (row.Protect)
        {
            right -= 22;
            AddIcon(null, IconKind.Lock, new Box(right + 3, y + 8, 20, 20), Skin.Accent);
        }
        AddText(null, text, fonts.Row, Skin.Paper, new Box(x, y + 5, right - timeW - x - 10, 25), true, false);
        AddText(null, time, fonts.Meta, Skin.Muted, new Box(right - timeW, y + 6, timeW, 24), true, false);
        right = width - Pad - 8;
        if (label.Length > 0)
        {
            int len = Math.Min(145, Measure(label, fonts.Meta) + 12);
            AddRound(null, new Box(right - len, y + 32, len, 21), Skin.Alpha(tone, 24), 6, true);
            AddText(null, label, fonts.Meta, tone, new Box(right - len, y + 32, len, 21), true, false, true);
            right -= len + 8;
        }
        var grid = row.Network.HasValue ? T("grid", row.Network.Value, Value(row.NetworkMax)) : "";
        if (grid.Length > 0)
        {
            int len = Math.Min(116, Measure(grid, fonts.Meta) + 3);
            AddText(null, grid, fonts.Meta, row.Network <= 2 ? Skin.DangerSoft : Skin.Muted,
                new Box(x, y + 32, len, 21), true, false);
            x += len + 10;
        }
        var meta = Join(row.Branch.Length > 0 ? T("branch", row.Branch) : "",
            row.Note.Length > 0 ? Moment(row) : "", FormatMark(row.Mark), !row.IsOnDisk ? ContextOf(row) : "");
        AddText(null, meta, fonts.Meta, Skin.Muted, new Box(x, y + 32, right - x, 21), true, false);
        rowTop[row.Id] = y;
        rowBottom[row.Id] = y + RowH;
        return y + RowH;
    }

    int LayoutSettings(int textW)
    {
        var inset = 14;
        var cx = Pad + inset;
        var cw = textW - inset * 2;
        var y = bodyTop + 14;

        y = AddSection(Strings.T(lang, "appearance"), y, cx, cw);
        var top = y;
        var cardH = 10 + 36 + 58 * 2 + 8 + (OperatingSystem.IsWindows() ? 40 : 0);
        AddCard(top, textW, cardH);
        var sy = AddThemePicker(top + 10, cx, cw);
        sy = AddSlider("slider-font", Strings.T(lang, "size"), Percent(draftScale), (draftScale - 0.85) / 0.5, sy, cx, cw);
        sy = AddSlider("slider-opacity", Strings.T(lang, "opacity"), Percent(draftOpacity), (draftOpacity - 0.4) / 0.6, sy, cx, cw);
        if (OperatingSystem.IsWindows())
        {
            AddText(null, Strings.T(lang, "previews"), fonts.Body, Skin.Paper, new Box(cx, sy, cw - 130, 30), true, false);
            AddButton("previews", Strings.T(lang, draftScreenshots ? "previews_on" : "previews_off"),
                new Box(cx + cw - 120, sy, 120, 30), draftScreenshots ? 1 : 0);
        }
        y = top + cardH + 20;

        return LayoutPreferences(y, textW, cx, cw);
    }

    void AddCard(int y, int width, int h)
    {
        var box = new Box(Pad, y, width, h);
        AddRound(null, box, Skin.Surface, CardRadius, true);
        AddStroke(null, box, Skin.Line, CardRadius, true);
    }

    int AddSection(string text, int y, int x, int w)
    {
        AddText(null, text, fonts.Small, Skin.Dim, new Box(x, y, w, 18), false, false);
        var tw = Measure(text, fonts.Small);
        var lx = x + tw + 12;
        var lw = x + w - lx;
        if (lw > 8) AddFill(null, new Box(lx, y + 9, lw, 1), Skin.LineSoft, false);
        return y + 24;
    }

    int AddThemePicker(int y, int x, int w)
    {
        AddText(null, Strings.T(lang, "theme"), fonts.Body, Skin.Paper, new Box(x, y, Math.Max(56, w - 152), 24), false, false);

        const int segH = 26;
        var labels = new[] { Strings.T(lang, "theme_light"), Strings.T(lang, "theme_dark") };
        var segW = Math.Max(Measure(labels[0], fonts.Small), Measure(labels[1], fonts.Small)) + 24;
        segW = Math.Clamp(segW, 58, Math.Max(58, (w - 96) / 2));
        var trackW = segW * 2 + 4;
        var tx = x + w - trackW;
        var ty = y + 1;
        AddRound(null, new Box(tx, ty, trackW, segH), Skin.Alpha(Skin.Field, 255), 9, false);
        AddStroke(null, new Box(tx, ty, trackW, segH), Skin.LineSoft, 9, false);

        for (var i = 0; i < labels.Length; i++)
        {
            var id = i == 0 ? "theme-light" : "theme-dark";
            var on = (i == 1) == draftDark;
            var box = new Box(tx + 2 + i * segW, ty + 2, segW, segH - 4);
            if (on) AddRound(id, box, Skin.Selection, 7, false, !busy);
            else AddRound(id, box, hover == id ? Skin.Hover : Colors.Transparent, 7, false, !busy);
            AddText(null, labels[i], fonts.Small, on ? Skin.Paper : Skin.Muted,
                new Box(box.X, box.Y, box.W, box.H), false, false, true);
        }
        return y + 36;
    }

    int AddSlider(string id, string label, string value, double at, int y, int x, int w)
    {
        AddText(null, label, fonts.Body, Skin.Paper, new Box(x, y, Math.Max(60, w - 64), 24), false, false);
        AddText(null, value, fonts.Small, Skin.Muted, new Box(x + w - 60, y, 60, 24), false, false, true);
        hot.Add(new Hot
        {
            Id = id,
            Kind = "slider",
            Box = new Box(x + 6, y + 28, w - 12, 22),
            Value = Math.Max(0, Math.Min(1, at)),
            Body = true,
            Enabled = !busy,
        });
        return y + 58;
    }

    int LayoutNote(int textW)
    {
        var prompt = Strings.T(lang, "note_q");
        var inset = 14;
        var cx = Pad + inset;
        var cw = textW - inset * 2;
        var promptH = MeasureHeight(prompt, fonts.Body, cw);
        const int fieldH = 52;
        var top = bodyTop + 24;
        var cardH = inset + promptH + 10 + fieldH + inset;
        AddCard(top, textW, cardH);

        AddText(null, prompt, fonts.Body, Skin.Muted, new Box(cx, top + inset, cw, promptH), true, true);
        var fy = top + inset + promptH + 10;

        noteField = new Box(cx, fy, cw, fieldH);
        AddRound(null, noteField, Skin.Field, 9, true);
        AddStroke(null, noteField, Skin.Alpha(Skin.Accent, 150), 9, true);

        var bottom = top + cardH;
        var row = SelectedRow();
        if (row != null)
        {
            var context = ContextOf(row);
            var moment = Moment(row);
            var line = context + (context.Length > 0 && moment.Length > 0 ? "  ·  " : "") + moment;
            if (line.Length > 0)
            {
                var lineH = MeasureHeight(line, fonts.Meta, cw);
                AddText(null, line, fonts.Meta, Skin.Dim, new Box(cx, bottom + 12, cw, lineH), true, true);
                bottom += 12 + lineH;
            }
        }
        return bottom;
    }

    int LayoutError(int y, int textW, int width)
    {
        var top = y + 28;
        var cx = width / 2;
        AddRound(null, new Box(cx - 26, top, 52, 52), Skin.Alpha(Skin.Warm, 26), 26, false);
        AddIcon(null, IconKind.Error, new Box(cx - 26, top + 8, 52, 36), Skin.Warm, 2.0);
        top += 68;
        top = AddCenterBlock(errorText, fonts.Body, Skin.Paper, top, textW - 16) + 8;
        top = AddCenterBlock(Strings.T(lang, "error_generic"), fonts.Meta, Skin.Muted, top, textW);
        return top;
    }

    void LayoutFooter(int width)
    {
        var y = footerTop + 15;
        var total = width - Pad * 2;
        if (busy)
        {
            AddText(null, Strings.T(lang, "working"), fonts.Body, Skin.Muted, new Box(Pad, y, total, 36), false, false);
            return;
        }

        if (page == Page.Main)
        {
            var chosen = SelectedRow();
            if (chosen != null)
            {
                if (chosen.IsRecycled)
                {
                    LayoutButtons(Pad, y, total, ["recover", "more"], [T("recover"), T("more")], 0, -1);
                    return;
                }
                if (chosen.Health == SaveHealth.Damaged)
                {
                    AddText(null, T("invalid"), fonts.Meta, Skin.DangerSoft, new Box(Pad, y, total - 126, 36), false, true);
                    AddButton("more", T("more"), new Box(width - Pad - 116, y, 116, 36), 0);
                    return;
                }
                var primary = Math.Max(136, (int)(total * 0.34));
                const int gap = 8;
                var rest = (total - primary - gap * 3) / 3;
                if (rest < 44) rest = 44;
                AddButton("back", Strings.T(lang, "back"), new Box(Pad, y, primary, 36), 1);
                var x = Pad + primary + gap;
                AddButton("note", Strings.T(lang, "note"), new Box(x, y, rest, 36), 0);
                x += rest + gap;
                AddButton("pin", T(chosen.Protect ? "unlock_step" : "lock_step"), new Box(x, y, rest, 36), 0);
                x += rest + gap;
                AddButton("more", T("more"), new Box(x, y, Math.Max(40, Pad + total - x), 36), 0);
                return;
            }
            if (Filtered(scope).Count > 0)
            {
                var play = !world.GameRunning && world.GameTarget != null;
                var hintW = play ? total - 124 : total;
                AddText(null, scope == Scope.Aside ? T("trash") + " · " + T("recover") : T("keys_hint") + " · Ctrl+F", fonts.Meta, Skin.Muted, new Box(Pad, y, Math.Max(60, hintW), 36), false, false);
                if (play) AddButton("open-game", Strings.T(lang, "open_game"), new Box(width - Pad - 116, y, 116, 36), 0);
            }
            return;
        }

        if (page == Page.Settings)
        {
            LayoutButtons(Pad, y, total, new[] { "settings-apply", "settings-cancel" },
                new[] { Strings.T(lang, "done"), Strings.T(lang, "cancel") }, 0, -1);
            return;
        }
        if (page == Page.Confirm)
        {
            if (NeedsReview)
            {
                LayoutButtons(Pad, y, total, ["review", "confirm-cancel"],
                    [T(world.SaveRootMissing ? "choose_save" : "retry"), T("cancel")], 0, -1);
                return;
            }
            if (closeToken != null)
            {
                // A second click on the original Restore button must never force-quit the game.
                LayoutButtons(Pad, y, total, ["confirm-cancel", "confirm-ok"], [T("cancel"), T("force_ok")], -1, 1);
                return;
            }
            var del = ask is Ask.Delete or Ask.Purge;
            var ok = T(ask switch
            {
                Ask.Delete => "trash",
                Ask.Purge => "purge",
                Ask.Undo => "undo",
                _ => "back"
            });
            LayoutButtons(Pad, y, total, ["confirm-ok", "confirm-cancel"], [ok, T("cancel")], del ? -1 : 0, del ? 0 : -1);
            return;
        }
        if (page == Page.Details)
        {
            LayoutButtons(Pad, y, total, ["folder", "delete"], [T("open_folder"), T(SelectedRow()?.IsRecycled == true ? "purge" : "delete")], -1, 1);
            return;
        }
        if (page == Page.Backups)
        {
            LayoutButtons(Pad, y, total, ["nav-back", "backup-dir"], [T("done"), T("backup_dir")], 0, -1);
            return;
        }
        if (page == Page.Result)
        {
            if (UndoRow is { Health: not SaveHealth.Damaged })
                LayoutButtons(Pad, y, total, ["nav-back", "undo"], [T("done"), T("undo")], 0, -1);
            else AddButton("nav-back", T("done"), new Box(Pad, y, total, 36), 1);
            return;
        }
        if (page == Page.Note)
        {
            LayoutButtons(Pad, y, total, new[] { "note-ok", "note-cancel" },
                new[] { Strings.T(lang, "done"), Strings.T(lang, "cancel") }, 0, -1);
            return;
        }
        if (page == Page.Error)
        {
            LayoutButtons(Pad, y, total, new[] { "error-log", "error-ok" },
                new[] { Strings.T(lang, "open_log"), Strings.T(lang, "ok") }, 1, -1);
        }
    }

    void LayoutButtons(int x, int y, int total, string[] ids, string[] labels, int primary, int danger)
    {
        var n = ids.Length;
        if (n == 0) return;
        const int gap = 8;
        var each = (total - gap * (n - 1)) / n;
        if (each < 54) each = 54;
        var used = 0;
        for (var i = 0; i < n; i++)
        {
            var bx = x + used;
            var bw = i == n - 1 ? Math.Max(40, total - used) : each;
            var variant = i == danger ? 2 : (i == primary ? 1 : 0);
            AddButton(ids[i], labels[i], new Box(bx, y, bw, 36), variant);
            used += bw + gap;
        }
    }

    void AddButton(string id, string text, Box box, int variant)
    {
        AddFill(id, box, Colors.Transparent, false);
        hot.Add(new Hot
        {
            Id = id,
            Kind = "button",
            Text = text,
            Font = fonts.Btn,
            Box = box,
            Variant = variant,
            Radius = 8,
            Enabled = !busy,
        });
    }

    void AddIconButton(string id, IconKind icon, Box box, bool on)
    {
        AddRound(id, box, on ? Skin.Hover : Colors.Transparent, box.H / 2, false);
        AddIcon(null, icon, box, on ? Skin.Paper : Skin.Muted);
    }

    void AddText(string? id, string text, UiFont font, Color color, Box box, bool body, bool wrap, bool center = false)
    {
        hot.Add(new Hot
        {
            Id = id,
            Kind = "text",
            Text = text ?? "",
            Font = font,
            Color = color,
            Box = box,
            Body = body,
            Wrap = wrap,
            Center = center,
        });
    }

    void AddIcon(string? id, IconKind icon, Box box, Color color, double thickness = 1.4)
    {
        hot.Add(new Hot
        {
            Id = id,
            Kind = "icon",
            Icon = icon,
            Box = box,
            Color = color,
            Value = thickness,
            Center = true,
        });
    }

    void AddFill(string? id, Box box, Color color, bool body)
    {
        AddRound(id, box, color, 0, body);
    }

    void AddRound(string? id, Box box, Color color, int radius, bool body, bool enabled = true)
    {
        hot.Add(new Hot
        {
            Id = id,
            Kind = "fill",
            Box = box,
            Body = body,
            Back = color,
            Radius = radius,
            Enabled = enabled,
        });
    }

    void AddStroke(string? id, Box box, Color color, int radius, bool body)
    {
        hot.Add(new Hot
        {
            Id = id,
            Kind = "stroke",
            Box = box,
            Body = body,
            Back = color,
            Radius = radius,
        });
    }

    int AddBlock(string? id, string text, UiFont font, Color color, int y, int textW, bool body)
    {
        if (string.IsNullOrEmpty(text)) return y;
        var h = MeasureHeight(text, font, textW);
        AddText(id, text, font, color, new Box(Pad, y, textW, h), body, true);
        return y + h;
    }

    int AddCenterBlock(string text, UiFont font, Color color, int y, int textW)
    {
        if (string.IsNullOrEmpty(text)) return y;
        var h = MeasureHeight(text, font, textW);
        AddText(null, text, font, color, new Box((BaseWidth - textW) / 2, y, textW, h), true, true, true);
        return y + h;
    }

    // ---------------------------------------------------------------- paint

    public override void Render(DrawingContext context)
    {
        if (Bounds.Width < 2 || Bounds.Height < 2) return;
        Build();

        var sx = Bounds.Width / BaseWidth;
        var sy = Bounds.Height / BaseHeight;
        using (context.PushTransform(Matrix.CreateScale(sx, sy)))
        {
            PaintAll(context);
        }
    }

    void PaintAll(DrawingContext context)
    {
        var card = new Rect(0.5, 0.5, BaseWidth - 1, BaseHeight - 1);
        context.DrawRectangle(Skin.Brush(Skin.Panel), null, Round(card, CardRadius));
        context.DrawLine(Skin.Pen(Skin.Gloss), new Point(CardRadius, 1), new Point(BaseWidth - CardRadius, 1));
        context.DrawRectangle(null, Skin.Pen(Skin.Line), Round(card, CardRadius));
        context.DrawLine(Skin.Pen(Skin.LineSoft), new Point(Pad, footerTop - 1), new Point(BaseWidth - Pad, footerTop - 1));

        using (context.PushClip(new Rect(0, bodyTop, BaseWidth, bodyHeight)))
        {
            DrawItems(context, true);
        }
        DrawItems(context, false);
        DrawScroll(context);
    }

    void DrawItems(DrawingContext context, bool body)
    {
        foreach (var item in hot)
        {
            if (item.Body != body) continue;
            var box = item.Body ? item.Box.Offset(0, -scroll) : item.Box;
            if (body && (box.Y + box.H < bodyTop || box.Y > bodyTop + bodyHeight)) continue;
            if (box.W <= 0 || box.H <= 0) continue;

            switch (item.Kind)
            {
                case "picture":
                    if (picture != null) context.DrawImage(picture, box.Rect);
                    break;
                case "fill":
                    if (item.Back.A == 0) continue;
                    context.DrawRectangle(Skin.Brush(item.Back), null, Round(box.Rect, item.Radius));
                    break;

                case "stroke":
                    if (item.Back.A == 0) continue;
                    context.DrawRectangle(null, Skin.Pen(item.Back), Round(box.Rect, item.Radius));
                    break;

                case "button":
                    DrawButton(context, item, box);
                    break;

                case "slider":
                    DrawSlider(context, item, box);
                    break;

                case "text":
                    DrawLabel(context, item, box);
                    break;

                case "icon":
                    Icons.Draw(context, item.Icon, box, item.Color, item.Value > 0 ? item.Value : 1.4);
                    break;
            }
        }
    }

    void DrawButton(DrawingContext context, Hot item, Box box)
    {
        Color back;
        Color edge;
        Color text;

        if (!item.Enabled)
        {
            back = Skin.Alpha(Skin.Field, 110);
            edge = Skin.Alpha(Skin.Line, 150);
            text = Skin.Dim;
        }
        else if (item.Variant == 2)
        {
            back = Skin.Danger;
            edge = Skin.Alpha(Skin.DangerSoft, 150);
            text = Skin.DangerText;
        }
        else if (item.Variant == 1)
        {
            back = Skin.Alpha(Skin.AccentDark, 250);
            edge = Skin.Alpha(Skin.Accent, 170);
            text = Skin.OnAccent;
        }
        else if (item.Variant == 3)
        {
            back = Skin.Alpha(Skin.Field, 215);
            edge = Skin.Alpha(Skin.Line, 220);
            text = Skin.DangerSoft;
        }
        else
        {
            back = Skin.Alpha(Skin.Field, 235);
            edge = Skin.Alpha(Skin.Line, 235);
            text = Skin.Paper;
        }

        if (item.Enabled && hover == item.Id)
        {
            if (item.Variant == 3)
            {
                back = Skin.Alpha(Skin.Danger, 205);
                edge = Skin.Alpha(Skin.DangerSoft, 220);
                text = Skin.DangerText;
            }
            else
            {
                back = Skin.Shift(back, item.Variant == 2 ? 18 : 12);
                edge = Skin.Shift(edge, 26);
            }
        }

        var radius = item.Radius > 0 ? item.Radius : 8;
        var geometry = Round(box.Rect, radius);
        context.DrawRectangle(Skin.Brush(back), Skin.Pen(edge), geometry);
        DrawLabel(context, new Hot
        {
            Text = item.Text,
            Font = item.Font,
            Color = text,
            Center = true,
        }, box);
    }

    void DrawSlider(DrawingContext context, Hot item, Box box)
    {
        var cy = box.Y + box.H / 2;
        const int trackH = 4;
        var track = new Box(box.X, cy - trackH / 2, box.W, trackH);
        context.DrawRectangle(Skin.Brush(Skin.Alpha(Skin.Line, 255)), null, Round(track.Rect, 2));

        var fillW = (int)Math.Round(box.W * item.Value);
        if (fillW >= 2)
        {
            var fill = new Box(box.X, cy - trackH / 2, fillW, trackH);
            context.DrawRectangle(Skin.Brush(Skin.Alpha(Skin.Accent, item.Enabled ? 255 : 130)), null, Round(fill.Rect, 2));
        }

        var kx = box.X + fillW;
        if (kx < box.X + 7) kx = box.X + 7;
        if (kx > box.Right - 7) kx = box.Right - 7;
        var kr = hover == item.Id ? 8 : 7;
        context.DrawEllipse(Skin.Brush(Skin.Alpha(Skin.Paper, item.Enabled ? 245 : 150)), null,
            new Point(kx, cy), kr, kr);
        context.DrawEllipse(null, Skin.Pen(Skin.Alpha(Skin.Accent, 220), 2), new Point(kx, cy), kr - 1, kr - 1);
    }

    void DrawLabel(DrawingContext context, Hot item, Box box)
    {
        if (string.IsNullOrEmpty(item.Text) || item.Font == null) return;

        var flow = Strings.IsRtl(lang) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var text = new FormattedText(
            item.Text,
            Strings.Culture(lang),
            flow,
            item.Font.Face,
            item.Font.Size,
            Skin.Brush(item.Color));

        text.MaxTextWidth = Math.Max(1, box.W);
        if (item.Wrap)
        {
            text.MaxTextHeight = Math.Max(1, box.H);
            text.Trimming = TextTrimming.None;
        }
        else
        {
            text.MaxLineCount = 1;
            text.Trimming = TextTrimming.CharacterEllipsis;
        }

        text.TextAlignment = item.Center
            ? TextAlignment.Center
            : (Strings.IsRtl(lang) ? TextAlignment.Right : TextAlignment.Left);

        var y = box.Y + (box.H - text.Height) / 2;
        context.DrawText(text, new Point(box.X, y));
    }

    void DrawScroll(DrawingContext context)
    {
        if (contentHeight <= bodyHeight || bodyHeight < 20) return;
        var thumb = Math.Max(24, bodyHeight * bodyHeight / contentHeight);
        var travel = Math.Max(1, contentHeight - bodyHeight);
        var y = bodyTop + (bodyHeight - thumb) * scroll / travel;
        var bar = new Box(BaseWidth - 7, y, 3, thumb);
        context.DrawRectangle(Skin.Brush(Skin.Alpha(Skin.Muted, 255)), null, Round(bar.Rect, 2));
    }

    static RoundedRect Round(Rect rect, int radius)
    {
        var d = radius * 2;
        if (d > rect.Width) d = (int)rect.Width;
        if (d > rect.Height) d = (int)rect.Height;
        if (d <= 1) return new RoundedRect(rect, 0, 0);
        return new RoundedRect(rect, d / 2.0, d / 2.0);
    }

    // ---------------------------------------------------------------- measuring

    /// <summary>Width of one line, measured the way <see cref="DrawLabel"/> draws it.</summary>
    int Measure(string text, UiFont font)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var flow = Strings.IsRtl(lang) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var ft = new FormattedText(text, Strings.Culture(lang), flow, font.Face, font.Size, Brushes.Black);
        return (int)Math.Ceiling(ft.Width) + 1;
    }

    /// <summary>Height of the text once wrapped into <paramref name="width"/>.</summary>
    int MeasureHeight(string text, UiFont font, int width)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var flow = Strings.IsRtl(lang) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var ft = new FormattedText(text, Strings.Culture(lang), flow, font.Face, font.Size, Brushes.Black)
        {
            MaxTextWidth = Math.Max(20, width),
        };
        return (int)Math.Ceiling(ft.Height) + 2;
    }

    // ---------------------------------------------------------------- data helpers

    string ProfileDisplay()
    {
        foreach (var info in world.Profiles)
        {
            if (info.Name == profile) return info.Display;
        }
        return profile;
    }

    bool HasProfile(string name)
    {
        foreach (var info in world.Profiles)
        {
            if (info.Name == name) return true;
        }
        return false;
    }

    string PickProfile(WorldState state)
    {
        var want = state.LastProfile;
        if (want.Length > 0 && !want.StartsWith("profile_", StringComparison.Ordinal)) want = "profile_" + want;
        foreach (var info in state.Profiles)
        {
            if (info.Name == want) return want;
        }
        return state.Profiles.Count > 0 ? state.Profiles[0].Name : "";
    }

    void CycleProfile(int direction)
    {
        if (world.Profiles.Count == 0) return;
        var index = 0;
        for (var i = 0; i < world.Profiles.Count; i++)
        {
            if (world.Profiles[i].Name == profile) index = i;
        }
        index = (index + direction + world.Profiles.Count) % world.Profiles.Count;
        profile = world.Profiles[index].Name;
        island = null;
        selected = "";
        scroll = 0;
        hover = "";
        HoverRowChanged?.Invoke(null);
        InvalidateVisual();
    }

    string RunFor(string who)
    {
        var current = world.Profiles.Find(p => p.Name == who)?.CurrentRun;
        if (!string.IsNullOrEmpty(current)) return current;
        for (var i = rows.Count - 1; i >= 0; i--)
        {
            if (rows[i].Profile == who && !rows[i].IsRecycled && rows[i].Health != SaveHealth.Damaged) return rows[i].Run;
        }
        return "";
    }

    IEnumerable<IGrouping<string, SnapshotRow>> Groups() =>
        Filtered(scope).GroupBy(Timeline.BattleKey);

    List<SnapshotRow> Filtered(Scope which) => searching
        ? Timeline.Filter(RowsFor(which), query, pinnedOnly, island, null) : RowsFor(which);

    List<SnapshotRow> VisibleRows() => Groups().Where(g => !collapsed.Contains(g.Key)).SelectMany(g => g).ToList();

    List<SnapshotRow> RowsFor(Scope which)
    {
        var list = new List<SnapshotRow>();
        var run = profile.Length > 0 ? RunFor(profile) : "";
        foreach (var row in rows)
        {
            if (profile.Length > 0 && row.Profile != profile) continue;
            var aside = row.IsRecycled;
            if (which == Scope.Aside)
            {
                if (aside) list.Add(row);
                continue;
            }
            if (aside) continue;
            if (which == Scope.Earlier)
            {
                if (run.Length == 0) continue;
                if (row.Run == run) continue;
                list.Add(row);
                continue;
            }
            if (run.Length == 0 || row.Run == run) list.Add(row);
        }
        list.Reverse();
        return list;
    }

    int Count(Scope which) => Filtered(which).Count;

    SnapshotRow? SelectedRow()
    {
        if (selected.Length == 0) return null;
        foreach (var row in Filtered(scope))
        {
            if (row.Id == selected && !collapsed.Contains(Timeline.BattleKey(row))) return row;
        }
        return null;
    }

    string StatusText(out Color color)
    {
        color = Skin.Dim;
        if (toast.Length > 0)
        {
            color = Skin.Warm;
            if (toast == "working") return Strings.T(lang, "working");
            if (toast == "same") return Strings.T(lang, "same");
            if (toast == "returned") return Strings.T(lang, "returned");
            if (toast == "install_done" || toast == "install_optional" || toast == "install_conflict"
                || toast is "uninstall_done" or "unchanged") return Strings.T(lang, toast);
            return Strings.T(lang, "saved");
        }
        if (world.Notice == "error")
        {
            color = Skin.Warm;
            return Strings.T(lang, "sync_error");
        }
        if (!loaded) return Strings.T(lang, "loading");
        if (!AutoCapture) return T("paused");
        if (Active is { HasSave: true, CurrentId.Length: 0, ReadError: false }) return T("unsaved_step");
        if (world.GameRunning)
        {
            color = Skin.Accent;
            return Strings.T(lang, "status_game");
        }
        return "";
    }

    string Moment(SnapshotRow row)
    {
        var turn = row.Turn ?? 0;
        var actions = row.Actions ?? 0;
        switch (row.Kind)
        {
            case "turn_start": return Strings.T(lang, "turn_start", turn);
            case "after_action": return Strings.T(lang, "after_action", turn, actions);
            case "end_turn": return Strings.T(lang, "end_turn", turn);
            case "deploy": return Strings.T(lang, "deploy");
            case "region_select": return Strings.T(lang, "region");
            case "island_map": return Strings.T(lang, "map");
            case "shop": return Strings.T(lang, "shop");
            case "mission_done": return Strings.T(lang, "done_battle");
            case "island_select": return Strings.T(lang, "pick");
        }
        return row.Turn != null ? Strings.T(lang, "turn", row.Turn.Value) : Strings.T(lang, "manual");
    }

    string Meta(SnapshotRow row)
    {
        var grid = "";
        if (row.Network != null && row.NetworkMax != null) grid = Strings.T(lang, "grid", row.Network.Value, row.NetworkMax.Value);
        var mark = FormatMark(row.Mark);
        if (grid.Length == 0) return mark;
        if (mark.Length == 0) return grid;
        return grid + "  ·  " + mark;
    }

    string FormatMark(string? code)
    {
        if (string.IsNullOrEmpty(code)) return "";
        var words = new List<string>();
        foreach (var part in code!.Split('|'))
        {
            if (part == "undo") words.Add(Strings.T(lang, "mark_undo"));
            else if (part == "noundo") words.Add(Strings.T(lang, "mark_noundo"));
            else if (part.StartsWith("pod:", StringComparison.Ordinal))
            {
                var xy = part[4..].Split(',');
                if (xy.Length == 2) words.Add(Strings.T(lang, "mark_pod", xy[0], xy[1]));
            }
            else if (part.StartsWith("at:", StringComparison.Ordinal))
            {
                var xy = part[3..].Split(',');
                if (xy.Length == 2) words.Add(Strings.T(lang, "mark_at", xy[0], xy[1]));
            }
            else if (part.StartsWith("spawn:", StringComparison.Ordinal))
            {
                var xy = part[6..].Split(',');
                if (xy.Length == 2) words.Add(Strings.T(lang, "mark_spawn", xy[0], xy[1]));
            }
            else if (part.StartsWith("kind:", StringComparison.Ordinal))
            {
                words.Add(KindLabel(part[5..]));
            }
            else if (part.StartsWith("region:", StringComparison.Ordinal))
            {
                var body = part[7..];
                var cut = body.LastIndexOf(':');
                if (cut > 0 && int.TryParse(body[(cut + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                    body = body[..cut];
                if (body.Length > 0) words.Add(body);
            }
        }
        return string.Join("  ·  ", words);
    }

    string KindLabel(string body)
    {
        var type = body;
        var hp = "";
        var cut = body.LastIndexOf(':');
        if (cut > 0 && int.TryParse(body[(cut + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            type = body[..cut];
            hp = " " + body[(cut + 1)..];
        }
        var gameRoot = session?.State.GameRoot ?? "";
        return PawnNames.Label(lang, gameRoot, type) + hp;
    }

    string ContextOf(SnapshotRow row)
    {
        var parts = new List<string>();
        if (row.Island is >= 0) parts.Add(Strings.T(lang, "island", row.Island.Value + 1));
        if (row.Name.Length > 0) parts.Add(row.Name);
        return string.Join(" · ", parts);
    }

    string WhenText(SnapshotRow row)
    {
        if (row.When == DateTime.MinValue) return "";
        var clock = row.When.ToString("HH:mm", CultureInfo.InvariantCulture);
        var today = DateTime.Now.Date;
        if (row.When.Date == today) return Strings.T(lang, "today", clock);
        if (row.When.Date == today.AddDays(-1)) return Strings.T(lang, "yesterday", clock);
        if (lang is "zh" or "zh-TW")
        {
            return row.When.Year == today.Year
                ? row.When.ToString("M'月'd'日' HH:mm", CultureInfo.InvariantCulture)
                : row.When.ToString("yyyy-M-d HH:mm", CultureInfo.InvariantCulture);
        }
        var culture = Strings.Culture(lang);
        return row.When.Year == today.Year
            ? row.When.ToString("MMM d HH:mm", culture)
            : row.When.ToString("yyyy-MM-dd HH:mm", culture);
    }

    // ---------------------------------------------------------------- input

    Point ToDesign(Point point)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0) return point;
        return new Point(point.X * BaseWidth / Bounds.Width, point.Y * BaseHeight / Bounds.Height);
    }

    string Hit(Point point)
    {
        for (var i = hot.Count - 1; i >= 0; i--)
        {
            var item = hot[i];
            if (item.Id == null || !item.Enabled) continue;
            var box = item.Body ? item.Box.Offset(0, -scroll) : item.Box;
            if (item.Body && (point.Y < bodyTop || point.Y > bodyTop + bodyHeight)) continue;
            if (box.Inflate(2).Contains(point)) return item.Id;
        }
        return "";
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = ToDesign(e.GetPosition(this));
        var id = Hit(point);
        if (draggingSlider)
        {
            SetSlider(point);
            return;
        }
        if (id != hover)
        {
            hover = id;
            if (id.StartsWith("h:", StringComparison.Ordinal))
            {
                var row = SelectedBy(id[2..]);
                HoverRowChanged?.Invoke(row);
            }
            else
            {
                HoverRowChanged?.Invoke(null);
            }
            InvalidateVisual();
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        hover = "";
        HoverRowChanged?.Invoke(null);
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (busy || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus();
        var point = ToDesign(e.GetPosition(this));
        pressId = Hit(point);

        if (pressId.StartsWith("slider-", StringComparison.Ordinal))
        {
            draggingSlider = true;
            draggingId = pressId;
            SetSlider(point);
            e.Pointer.Capture(this);
            return;
        }

        if ((pressId.Length == 0 || pressId == "head") && point.Y < HeaderH)
        {
            if (TopLevel.GetTopLevel(this) is Window window) window.BeginMoveDrag(e);
            return;
        }

        if (pressId.StartsWith("h:", StringComparison.Ordinal))
        {
            var row = SelectedBy(pressId[2..]);
            if (row != null)
            {
                selected = row.Id;
                var now = DateTime.UtcNow;
                if (lastClickId == pressId && (now - lastClickAt).TotalMilliseconds < 420)
                {
                    lastClickId = "";
                    OpenAsk(Ask.Back);
                    return;
                }
                lastClickId = pressId;
                lastClickAt = now;
                InvalidateVisual();
            }
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var point = ToDesign(e.GetPosition(this));

        if (draggingSlider)
        {
            draggingSlider = false;
            draggingId = "";
            e.Pointer.Capture(null);
            InvalidateVisual();
            return;
        }

        var id = Hit(point);
        if (id.Length > 0 && id == pressId) Click(id);
        pressId = "";
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var max = Math.Max(0, contentHeight - bodyHeight);
        if (max == 0) return;
        scroll = Math.Clamp(scroll - (int)(e.Delta.Y * 52), 0, max);
        hover = "";
        HoverRowChanged?.Invoke(null);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || busy) return;

        if (page == Page.Main && e.Key == Key.F && e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
        {
            BeginSearch();
            e.Handled = true;
            return;
        }
        if (page == Page.Backups && e.Key is Key.Left or Key.Right)
        {
            CycleProfile(e.Key == Key.Left ? -1 : 1);
            e.Handled = true;
            return;
        }
        if (page != Page.Main && e.Key is Key.PageUp or Key.PageDown or Key.Up or Key.Down)
        {
            scroll += e.Key switch { Key.Up => -50, Key.Down => 50, Key.PageUp => -bodyHeight, _ => bodyHeight };
            ClampScroll();
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (page == Page.Main && e.KeyModifiers == KeyModifiers.None && HandleListKey(e.Key))
        {
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                if (page != Page.Main)
                {
                    ClosePage();
                    e.Handled = true;
                }
                return;

            case Key.Up:
            case Key.Down:
                if (page != Page.Main) return;
                MoveSelection(e.Key == Key.Down ? 1 : -1);
                e.Handled = true;
                return;

            case Key.Enter:
                if (page == Page.Main && selected.Length > 0)
                {
                    OpenAsk(Ask.Back);
                    e.Handled = true;
                }
                return;

            case Key.Delete:
                if (page == Page.Main && selected.Length > 0)
                {
                    OpenAsk(Ask.Delete);
                    e.Handled = true;
                }
                return;
        }
    }

    bool HandleListKey(Key key)
    {
        switch (key)
        {
            case Key.D1 or Key.NumPad1: Click("tab-0"); break;
            case Key.D2 or Key.NumPad2: Click("tab-1"); break;
            case Key.D3 or Key.NumPad3: Click("tab-2"); break;
            case Key.Left or Key.Right:
                scope = (Scope)(((int)scope + (key == Key.Left ? 2 : 1)) % 3);
                ResetList();
                break;
            case Key.Space: PostPin(); break;
            case Key.N: OpenNote(); break;
            case Key.Home: MoveSelection(-rows.Count - 1); break;
            case Key.End: MoveSelection(rows.Count + 1); break;
            case Key.Escape: if (searching) EndSearch(); else ResetList(); break;
            default: return false;
        }
        return true;
    }

    void MoveSelection(int direction)
    {
        var list = VisibleRows();
        if (list.Count == 0) return;
        var index = list.FindIndex(row => row.Id == selected);
        if (index < 0) index = direction > 0 ? -1 : list.Count;
        index = Math.Clamp(index + direction, 0, list.Count - 1);
        selected = list[index].Id;
        EnsureSelectedVisible();
        InvalidateVisual();
    }

    void SetSlider(Point point)
    {
        foreach (var item in hot)
        {
            if (item.Id != draggingId || item.Kind != "slider") continue;
            var at = Math.Clamp((point.X - item.Box.X) / Math.Max(1, item.Box.W), 0, 1);
            item.Value = at;
            if (draggingId == "slider-font") draftScale = 0.85 + at * 0.5;
            if (draggingId == "slider-opacity") draftOpacity = 0.4 + at * 0.6;
            AppearanceChanged?.Invoke();
            InvalidateVisual();
            return;
        }
    }

    SnapshotRow? SelectedBy(string id)
    {
        foreach (var row in rows)
        {
            if (row.Id == id) return row;
        }
        return null;
    }

    // ---------------------------------------------------------------- actions

    void Click(string id)
    {
        if (busy || ExtraClick(id)) return;
        switch (id)
        {
            case "close":
                if (TopLevel.GetTopLevel(this) is Window window) window.Close();
                return;
            case "gear":
                OpenSettings();
                return;
            case "nav-back":
                ClosePage();
                return;
            case "tab-0":
                scope = Scope.Run;
                ResetList();
                return;
            case "tab-1":
                scope = Scope.Earlier;
                ResetList();
                return;
            case "tab-2":
                scope = Scope.Aside;
                ResetList();
                return;
            case "profile-prev":
                CycleProfile(-1);
                return;
            case "profile-next":
                CycleProfile(1);
                return;
            case "capture":
                PostCapture();
                return;
            case "open-game":
                PostOpen();
                return;
            case "back":
                OpenAsk(Ask.Back);
                return;
            case "delete":
                OpenAsk(Ask.Delete);
                return;
            case "note":
                OpenNote();
                return;
            case "pin":
                PostPin();
                return;
            case "confirm-ok":
                Confirm();
                return;
            case "confirm-cancel": ClosePage(); return;
            case "note-ok":
                PostNote();
                return;
            case "note-cancel":
                CancelNote();
                return;
            case "settings-apply":
                ApplySettings();
                return;
            case "settings-cancel": ClosePage(); return;
            case "previews":
                draftScreenshots = !draftScreenshots;
                InvalidateVisual();
                return;
            case "theme-light":
                SetTheme(false);
                return;
            case "theme-dark":
                SetTheme(true);
                return;
            case "settings-log":
                OpenWithShell(Path.Combine(DataFolder, "log.txt"));
                return;
            case "settings-data":
                OpenWithShell(DataFolder);
                return;
            case "settings-install":
                PostInstall(true);
                return;
            case "settings-uninstall":
                PostInstall(false);
                return;
            case "error-log":
                OpenWithShell(Path.Combine(DataFolder, "log.txt"));
                return;
            case "error-ok":
                page = Page.Main;
                InvalidateVisual();
                return;
        }
    }

    void ResetList()
    {
        selected = "";
        scroll = 0;
        hover = "";
        HoverRowChanged?.Invoke(null);
        InvalidateVisual();
    }

    void ClosePage()
    {
        ReleasePicture();
        closeToken = null;
        scroll = 0;
        if (page == Page.Confirm && ask == Ask.Undo)
        {
            page = confirmOrigin;
            ask = Ask.None;
            InvalidateVisual();
            return;
        }
        if (page == Page.Backups && fromSettings)
        {
            fromSettings = false;
            ShowPage(Page.Settings);
            scroll = settingsScroll;
            return;
        }
        if (page == Page.Confirm && ask is Ask.Delete or Ask.Purge && confirmOrigin == Page.Details && SelectedRow() != null)
        {
            ask = Ask.None;
            ShowPage(Page.Details);
            return;
        }
        if (page == Page.Note) noteDraft = noteOriginal;
        if (page == Page.Settings)
        {
            draftScale = userScale;
            draftOpacity = opacity;
            RestoreTheme();
        }
        page = Page.Main;
        ask = Ask.None;
        Build();
        EnsureSelectedVisible();
        AppearanceChanged?.Invoke();
        InvalidateVisual();
    }

    void SetTheme(bool useDark)
    {
        if (draftDark == useDark) return;
        draftDark = useDark;
        Skin.Use(useDark ? Skin.Dark : Skin.Light);
        ThemeChanged?.Invoke();
        InvalidateVisual();
    }

    void RestoreTheme()
    {
        draftDark = dark;
        Skin.Use(dark ? Skin.Dark : Skin.Light);
        ThemeChanged?.Invoke();
    }

    void OpenNote()
    {
        var row = SelectedRow();
        if (row == null) return;
        if (row.IsRecycled || row.Health == SaveHealth.Damaged) return;
        HoverRowChanged?.Invoke(null);
        noteDraft = row.Note;
        noteOriginal = row.Note;
        page = Page.Note;
        scroll = 0;
        ask = Ask.None;
        Build();
        InvalidateVisual();
        NoteOpened?.Invoke();
    }

    void OpenSettings()
    {
        fromSettings = false;
        draftScale = userScale;
        draftOpacity = opacity;
        draftDark = dark;
        draftCapture = AutoCapture;
        draftDays = RetentionDays;
        draftScreenshots = Screenshots;
        HoverRowChanged?.Invoke(null);
        page = Page.Settings;
        ask = Ask.None;
        scroll = 0;
        InvalidateVisual();
    }

    void ApplySettings()
    {
        if (!SaveAppearance())
        {
            RestoreTheme();
            errorText = T("settings_error");
            ShowPage(Page.Error);
            return;
        }
        AutoCapture = draftCapture;
        RetentionDays = draftDays;
        session?.Configure(AutoCapture, RetentionDays);
        Screenshots = draftScreenshots;
        userScale = Math.Clamp(draftScale, 0.85, 1.35);
        opacity = Math.Clamp(draftOpacity, 0.4, 1.0);
        if (dark != draftDark)
        {
            dark = draftDark;
            Skin.Use(dark ? Skin.Dark : Skin.Light);
            ThemeChanged?.Invoke();
        }
        page = Page.Main;
        scroll = 0;
        Build();
        EnsureSelectedVisible();
        AppearanceChanged?.Invoke();
        InvalidateVisual();
    }

    bool SaveAppearance()
    {
        if (session == null) return true;
        var state = UiState.Load(session.Paths.UiStatePath);
        state.Opacity = draftOpacity;
        state.Scale = draftScale;
        state.Dark = draftDark;
        state.AutoCapture = draftCapture;
        state.RetentionDays = draftDays;
        state.Screenshots = draftScreenshots;
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            state.X = window.Position.X;
            state.Y = window.Position.Y;
        }
        return state.Save(session.Paths.UiStatePath);
    }

    void PostCapture()
    {
        if (session == null || !CanCapture) return;
        var who = profile;
        CaptureResult? result = null;
        RunAction(() =>
        {
            result = session.Capture(who);
            session.Sync();
        },
        () =>
        {
            toast = result?.State == CaptureState.Same ? "same" : "saved";
            toastUntil = DateTime.UtcNow.AddSeconds(4);
            if (result?.Path == null) return;
            scope = Scope.Run;
            EndSearch();
            collapsed.Clear();
            selected = rows.FirstOrDefault(row => row.Path == result.Path)?.Id ?? "";
            Build();
            EnsureSelectedVisible();
        });
    }

    void PostOpen()
    {
        if (session == null) return;
        RunAction(() =>
        {
            session.Open(profile);
            session.Sync();
        },
        () =>
        {
            toast = "";
            InvalidateVisual();
        });
    }

    void PostNote()
    {
        var row = SelectedRow();
        if (session == null || row == null) return;
        var text = noteDraft.Trim();
        if (text.Length > RewindInfo.NoteMaxLength) text = text[..RewindInfo.NoteMaxLength];
        page = Page.Main;
        RunAction(() =>
        {
            session.SetNote(row.Path, text);
            session.Sync();
        }, () => { Build(); EnsureSelectedVisible(); });
    }

    void PostPin()
    {
        var row = SelectedRow();
        if (session == null || row == null) return;
        if (row.IsRecycled || row.Health == SaveHealth.Damaged) return;
        RunAction(() =>
        {
            session.SetProtected(row.Path, !row.Protect);
            session.Sync();
        });
    }

    void PostInstall(bool install)
    {
        if (session == null) return;
        RunAction(() =>
        {
            var game = GameService.Find(session.Paths, world.GameTarget)
                       ?? throw new RewindException("E_GAME_MISSING", "Into the Breach was not found");
            var result = install
                ? InstallService.Install(session.Paths, game)
                : InstallService.Uninstall(session.Paths, game);
            lastInstallCode = result.Code;
            session.Sync();
        },
        () =>
        {
            toast = install
                ? lastInstallCode switch
                {
                    "no_scripts" => "install_optional",
                    "conflict" => "install_conflict",
                    _ => "install_done",
                }
                : lastInstallCode == "removed" ? "uninstall_done" : "unchanged";
            toastUntil = DateTime.UtcNow.AddSeconds(6);
            lastNotice = toast;
        });
    }

    string lastInstallCode = "";

    void RunAction(Action work, Action? done = null)
    {
        if (busy) return;
        var confirming = page == Page.Confirm;
        busy = true;
        toast = "working";
        toastUntil = DateTime.UtcNow.AddMinutes(2);
        InvalidateVisual();

        Task.Run(() =>
        {
            string? pending = null;
            string? failure = null;
            try
            {
                work();
            }
            catch (ClosePendingException ex) { pending = ex.Token; }
            catch (Exception ex)
            {
                failure = ex is UnauthorizedAccessException && confirming ? "E_SAVE_WRITE" : ex.Message;
                Log.Error(work.Method.Name + ": " + ex, "window");
            }

            Dispatcher.UIThread.Post(() =>
            {
                busy = false;
                if (pending != null)
                {
                    toast = "";
                    closeToken = pending;
                    page = Page.Confirm;
                    scroll = 0;
                    InvalidateVisual();
                    return;
                }
                if (failure != null)
                {
                    toast = "";
                    errorText = Friendly(failure);
                    fromSettings = false;
                    RestoreTheme();
                    scroll = 0;
                    page = Page.Error;
                    InvalidateVisual();
                    return;
                }
                if (session != null) Apply(session.State);
                if (toast == "working") toast = "";
                done?.Invoke();
                InvalidateVisual();
            });
        });
    }

    string Friendly(string message)
    {
        if (message.Contains("E_REVIEW_CHANGED", StringComparison.Ordinal)) return T("changed");
        if (message.Contains("E_SAVE_UNSTABLE", StringComparison.Ordinal)) return T("unstable");
        if (message.Contains("E_SAVE_WRITE", StringComparison.Ordinal)) return T("cannot_write");
        if (message.Contains("E_SNAPSHOT_TRASH", StringComparison.Ordinal)) return T("trash_entry");
        if (message.Contains("E_GAME_MISSING", StringComparison.Ordinal)) return Strings.T(lang, "error_game_missing");
        if (message.Contains("E_GAME_RUNNING", StringComparison.Ordinal)) return Strings.T(lang, "error_game_running");
        if (message.Contains("E_SNAPSHOT", StringComparison.Ordinal)
            || message.Contains("E_MANIFEST", StringComparison.Ordinal)) return Strings.T(lang, "error_snapshot");
        if (message.Contains("E_SAVE_DIR", StringComparison.Ordinal)) return T("bad_root");
        return Strings.T(lang, "error_generic") + " " + message;
    }

    static void OpenWithShell(string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS())
                Process.Start(new ProcessStartInfo("open") { ArgumentList = { path } });
            else
                Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList = { path } });
        }
        catch (Exception ex)
        {
            Log.Warn("Could not open " + path + ": " + ex.Message, "window");
        }
    }

    void EnsureSelectedVisible()
    {
        if (selected.Length == 0) return;
        if (!rowTop.TryGetValue(selected, out var top) || !rowBottom.TryGetValue(selected, out var bottom)) return;
        if (top - scroll < bodyTop) scroll = top - bodyTop;
        else if (bottom - scroll > bodyTop + bodyHeight) scroll = bottom - bodyTop - bodyHeight + 4;
        ClampScroll();
    }

    void ClampScroll()
    {
        var max = Math.Max(0, contentHeight - bodyHeight);
        scroll = Math.Clamp(scroll, 0, max);
    }

    static string Percent(double value) => ((int)Math.Round(value * 100)).ToString(CultureInfo.InvariantCulture) + "%";
}
