using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Rewind;

namespace Rewind.Desktop;

/// <summary>The window shell: the drawn surface, the note field and the idle work.</summary>
public sealed class MainWindow : Window
{
    readonly AppSession session;
    readonly RewindSurface surface;
    readonly TextBox noteBox;
    readonly Canvas overlay;
    readonly DispatcherTimer timer;
    readonly CancellationTokenSource closing = new();
    readonly UiState ui;

    Point pointer;
    DateTime lastSync = DateTime.MinValue;
    PreviewWindow? preview;
    string noteFont = "";
    bool syncing;

    public MainWindow(AppSession session)
    {
        this.session = session;
        ui = UiState.Load(session.Paths.UiStatePath);

        Title = "Rewind";
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        ShowInTaskbar = true;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;
        Width = RewindSurface.BaseWidth;
        Height = RewindSurface.BaseHeight;

        surface = new RewindSurface();
        surface.SetInitialTheme(ui.Dark);
        surface.Screenshots = ui.Screenshots;
        surface.SetInitialAppearance(ui.Scale, ui.Opacity);
        surface.Attach(session);
        surface.AppearanceChanged += OnAppearanceChanged;
        surface.ThemeChanged += OnThemeChanged;
        surface.HoverRowChanged += ShowPreview;
        surface.NoteOpened += ShowNoteField;
        surface.ChooseFolder += async game =>
        {
            try
            {
                var result = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = Strings.T(surface.Language, game ? "choose_game" : "choose_save")
                });
                if (result.Count > 0 && result[0].TryGetLocalPath() is { } path) surface.FolderChosen(game, path);
            }
            catch (Exception ex) { Log.Warn("Folder picker: " + ex.Message, "window"); }
        };

        overlay = new Canvas();
        noteBox = new TextBox
        {
            IsVisible = false,
            MaxLength = RewindInfo.NoteMaxLength,
            AcceptsReturn = false,
            TextWrapping = TextWrapping.NoWrap,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Background = Skin.Brush(Skin.Field),
            Foreground = Skin.Brush(Skin.Paper),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(9),
            CaretBrush = Skin.Brush(Skin.Accent),
            SelectionBrush = Skin.Brush(Skin.Alpha(Skin.Accent, 90)),
            Padding = new Thickness(10, 0, 10, 0),
            // Same family as the drawn surface, so a note in Chinese, Japanese or Korean is
            // typed and shown in a face that has the glyphs.
            FontFamily = new FontFamily(surface.UiFontFamily),
        };
        noteBox.TextChanged += (_, _) =>
        {
            if (surface.SearchVisible) surface.Query = noteBox.Text ?? "";
            else if (surface.NoteVisible) surface.NoteDraft = noteBox.Text ?? "";
        };
        noteBox.KeyDown += OnNoteKey;
        overlay.Children.Add(noteBox);
        ApplyThemeChrome();

        var root = new Grid();
        root.Children.Add(surface);
        root.Children.Add(overlay);
        Content = root;

        Opened += OnOpened;
        Closing += (_, e) => e.Cancel = surface.IsBusy;
        Closed += OnClosed;
        PointerMoved += (_, e) => pointer = e.GetPosition(this);

        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        timer.Tick += OnTick;
    }

    void OnOpened(object? sender, EventArgs e)
    {
        RefreshUnit();
        PlaceFirstTime();
        ApplyOpacity();
        noteBox.FontSize = 13 * surface.Unit;

        surface.Focus();
        timer.Start();
        _ = SyncLoopAsync(closing.Token);
        Log.Info("Window opened, language " + surface.Language, "window");
    }

    void OnClosed(object? sender, EventArgs e)
    {
        closing.Cancel();
        timer.Stop();
        preview?.Close();
        surface.ReleasePicture();
        ui.AutoCapture = surface.AutoCapture;
        ui.RetentionDays = surface.RetentionDays;
        ui.Opacity = surface.SavedOpacity;
        ui.Scale = surface.UserScale;
        ui.Dark = surface.Dark;
        ui.Screenshots = surface.Screenshots;
        ui.X = Position.X;
        ui.Y = Position.Y;
        ui.Save(session.Paths.UiStatePath);
        session.Dispose();
        Log.Info("Window closed", "window");
    }

    async Task SyncLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (syncing)
                {
                    await Task.Delay(400, token);
                    continue;
                }
                syncing = true;
                var capture = surface.Screenshots && OperatingSystem.IsWindows();
                var state = await Task.Run(() =>
                {
                    var current = session.Sync();
                    if (capture && current.GameRunning && current.LastProfile.Length > 0)
                    {
                        try
                        {
                            var png = Platform.WindowsGameWindow.CapturePng();
                            if (png != null) session.CacheFrame("profile_" + current.LastProfile, png);
                        }
                        catch (Exception ex)
                        {
                            Log.Warn("Preview unavailable: " + ex.Message, "capture");
                        }
                    }
                    return current;
                }, token);
                if (!token.IsCancellationRequested && !surface.IsBusy) surface.Apply(state);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Log.Error("Background sync failed: " + ex, "window");
            }
            finally
            {
                syncing = false;
            }

            try
            {
                await Task.Delay(900, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    void OnTick(object? sender, EventArgs e)
    {
        surface.Tick();
        ApplyOpacity();
        UpdateNoteField();

        if (!string.IsNullOrEmpty(session.Paths.ShowRequestPath)
            && File.Exists(session.Paths.ShowRequestPath))
        {
            try
            {
                File.Delete(session.Paths.ShowRequestPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return;
            }
            ShowFromOtherInstance();
        }

        if ((DateTime.UtcNow - lastSync).TotalSeconds >= 2)
        {
            lastSync = DateTime.UtcNow;
            RefreshUnit();
        }
    }

    void ShowFromOtherInstance()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        surface.InvalidateVisual();
    }

    void ApplyOpacity()
    {
        var wanted = Math.Clamp(surface.EffectiveOpacity, 0.35, 1.0);
        if (Math.Abs(Opacity - wanted) > 0.01) Opacity = wanted;
    }

    void OnAppearanceChanged()
    {
        RefreshUnit();
        if (IsVisible)
        {
            ui.X = Position.X;
            ui.Y = Position.Y;
            PlaceFirstTime();
        }
        ApplyOpacity();
    }

    void OnThemeChanged()
    {
        ApplyThemeChrome();
        preview?.Close();
        preview = null;
    }

    void ApplyThemeChrome()
    {
        if (Application.Current != null)
        {
            Application.Current.RequestedThemeVariant = Skin.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        noteBox.Background = Skin.Brush(Skin.Field);
        noteBox.Foreground = Skin.Brush(Skin.Paper);
        noteBox.CaretBrush = Skin.Brush(Skin.Accent);
        noteBox.SelectionBrush = Skin.Brush(Skin.Alpha(Skin.Accent, 90));
    }

    void RefreshUnit()
    {
        SyncNoteFont();

        var unit = ScreenUnit();
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        var limit = screen == null ? 2 : Math.Min(
            (screen.WorkingArea.Width - 8) / (screen.Scaling * RewindSurface.BaseWidth),
            (screen.WorkingArea.Height - 8) / (screen.Scaling * RewindSurface.BaseHeight));
        surface.SetLayoutUnit(unit, Math.Max(0.1, limit));

        var width = RewindSurface.BaseWidth * surface.Unit;
        var height = RewindSurface.BaseHeight * surface.Unit;
        if (Math.Abs(Width - width) > 0.5) Width = width;
        if (Math.Abs(Height - height) > 0.5) Height = height;
        if (noteBox != null) noteBox.FontSize = 13 * surface.Unit;
    }

    /// <summary>Keeps the note field on the family the surface picked for the game's language.</summary>
    void SyncNoteFont()
    {
        if (noteBox == null) return;
        var family = surface.UiFontFamily;
        if (family == noteFont) return;
        noteFont = family;
        noteBox.FontFamily = new FontFamily(family);
    }

    double ScreenUnit()
    {
        if (OperatingSystem.IsWindows() && Platform.WindowsGameWindow.TryGetRect(out var game))
        {
            return Math.Clamp(game.Height / (720.0 * RenderScaling), 0.95, 1.35);
        }

        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen == null) return 1.0;
        var height = screen.WorkingArea.Height / Math.Max(0.5, screen.Scaling);
        return Math.Clamp(height / 900.0, 0.8, 1.45);
    }

    void PlaceFirstTime()
    {
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen == null)
        {
            Position = new PixelPoint(80, 80);
            return;
        }

        var area = screen.WorkingArea;
        var scale = Math.Max(0.5, screen.Scaling);
        var width = (int)Math.Round(Width * scale);
        var height = (int)Math.Round(Height * scale);

        var x = ui.X;
        var y = ui.Y;
        if (x == int.MinValue || y == int.MinValue)
        {
            x = (area.X + area.Width) - width - 12;
            y = area.Y + Math.Max(0, (area.Height - height) / 2);
        }

        x = Math.Clamp(x, area.X, Math.Max(area.X, (area.X + area.Width) - width));
        y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Y + area.Height - height));
        Position = new PixelPoint(x, y);
    }

    void ShowNoteField()
    {
        var box = surface.SearchVisible ? surface.SearchBox : surface.NoteBox;
        var unit = surface.Unit;
        Canvas.SetLeft(noteBox, box.X * unit + 1);
        Canvas.SetTop(noteBox, box.Y * unit + 1);
        noteBox.Width = Math.Max(20, box.W * unit - 2);
        noteBox.Height = Math.Max(18, box.H * unit - 2);
        noteBox.FontSize = 13 * unit;
        noteBox.Watermark = surface.SearchVisible ? surface.SearchHint : null;
        noteBox.Text = surface.SearchVisible ? surface.Query : surface.NoteDraft;
        noteBox.IsVisible = true;
        noteBox.Focus();
        noteBox.CaretIndex = noteBox.Text?.Length ?? 0;
    }

    void UpdateNoteField()
    {
        if (!surface.NoteVisible && !surface.SearchVisible)
        {
            if (noteBox.IsVisible)
            {
                noteBox.IsVisible = false;
                surface.Focus();
            }
            return;
        }

        if (!noteBox.IsVisible || surface.SearchVisible != (noteBox.Watermark != null))
        {
            ShowNoteField();
            return;
        }
        var box = surface.SearchVisible ? surface.SearchBox : surface.NoteBox;
        var unit = surface.Unit;
        var left = box.X * unit + 1;
        var top = box.Y * unit + 1;
        if (Math.Abs(Canvas.GetLeft(noteBox) - left) > 1) Canvas.SetLeft(noteBox, left);
        if (Math.Abs(Canvas.GetTop(noteBox) - top) > 1) Canvas.SetTop(noteBox, top);
        var width = Math.Max(20, box.W * unit - 2);
        var height = Math.Max(18, box.H * unit - 2);
        if (Math.Abs(noteBox.Width - width) > 0.5) noteBox.Width = width;
        if (Math.Abs(noteBox.Height - height) > 0.5) noteBox.Height = height;
    }

    void OnNoteKey(object? sender, KeyEventArgs e)
    {
        if (surface.SearchVisible)
        {
            if (e.Key is Key.Enter or Key.Escape or Key.Down)
            {
                if (e.Key == Key.Escape) surface.EndSearch();
                surface.Focus();
                e.Handled = true;
            }
            return;
        }
        if (e.Key == Key.Enter)
        {
            surface.CommitNote();
            noteBox.IsVisible = false;
            surface.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            surface.CancelNote();
            noteBox.IsVisible = false;
            surface.Focus();
            e.Handled = true;
        }
    }

    void ShowPreview(SnapshotRow? row)
    {
        if (row == null || row.Path.Length == 0)
        {
            preview?.Hide();
            return;
        }

        var image = row.Path + Path.DirectorySeparatorChar + "screen.png";
        Bitmap? bitmap = null;
        try
        {
            if (new FileInfo(image) is not { Exists: true, LinkTarget: null, Length: > 0 and <= 32000000 })
            {
                preview?.Hide();
                return;
            }
            using var stream = File.OpenRead(image);
            bitmap = Bitmap.DecodeToWidth(stream, 960);
        }
        catch (Exception ex)
        {
            preview?.Hide();
            Log.Warn("Could not open the picture: " + ex.Message, "window");
            return;
        }

        if (preview == null)
        {
            preview = new PreviewWindow();
            preview.Closed += (_, _) => preview = null;
        }
        preview.SetImage(bitmap);

        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        var area = screen?.WorkingArea ?? new PixelRect(0, 0, 1920, 1080);
        var scale = screen?.Scaling ?? 1.0;
        var x = Position.X + (int)Math.Round(pointer.X * scale) + 26;
        var y = Position.Y + (int)Math.Round(pointer.Y * scale) - 40;
        var previewWidth = (int)Math.Round(preview.Width * scale);
        var previewHeight = (int)Math.Round(preview.Height * scale);
        if (x + previewWidth > area.Right) x -= previewWidth + 52;
        x = Math.Clamp(x, area.X, Math.Max(area.X, area.X + area.Width - previewWidth));
        y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Y + area.Height - previewHeight));
        preview.Position = new PixelPoint(x, y);
        preview.Show();
    }
}
