using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Rewind.Desktop;

/// <summary>One colour scheme. Two are built in; a field is meant to be read through <see cref="Skin"/>.</summary>
public sealed class Palette
{
    public required bool Dark { get; init; }

    public required Color Panel { get; init; }

    public required Color Surface { get; init; }

    public required Color Field { get; init; }

    public required Color Line { get; init; }

    public required Color LineSoft { get; init; }

    public required Color Accent { get; init; }

    public required Color AccentDark { get; init; }

    public required Color OnAccent { get; init; }

    public required Color Paper { get; init; }

    public required Color Muted { get; init; }

    public required Color Dim { get; init; }

    public required Color Warm { get; init; }

    public required Color Danger { get; init; }

    public required Color DangerText { get; init; }

    public required Color DangerSoft { get; init; }

    /// <summary>Washed over a row or a button when the pointer rests on it.</summary>
    public required Color Hover { get; init; }

    /// <summary>The chosen tab or row.</summary>
    public required Color Selection { get; init; }

    /// <summary>The hairline along the top edge of the window.</summary>
    public required Color Gloss { get; init; }
}

/// <summary>The palette in use and the type used by the window, in design units.</summary>
public static class Skin
{
    public static readonly Palette Dark = new()
    {
        Dark = true,
        Panel = Color.Parse("#0C1318"),
        Surface = Color.Parse("#111A20"),
        Field = Color.Parse("#17232A"),
        Line = Color.Parse("#2A3C43"),
        LineSoft = Color.Parse("#1D2B31"),
        Accent = Color.Parse("#5FCFC7"),
        AccentDark = Color.Parse("#104A4D"),
        OnAccent = Color.Parse("#EAF1EF"),
        Paper = Color.Parse("#EAF1EF"),
        Muted = Color.Parse("#95A8AB"),
        Dim = Color.Parse("#8BA1A7"),
        Warm = Color.Parse("#E7C279"),
        Danger = Color.Parse("#923C36"),
        DangerText = Color.Parse("#FFE5DF"),
        DangerSoft = Color.Parse("#DE8278"),
        Hover = Color.FromArgb(28, 255, 255, 255),
        Selection = Color.FromArgb(42, 95, 207, 199),
        Gloss = Color.FromArgb(22, 255, 255, 255),
    };

    public static readonly Palette Light = new()
    {
        Dark = false,
        Panel = Color.Parse("#F2F6F5"),
        Surface = Color.Parse("#FFFFFF"),
        Field = Color.Parse("#E4ECEA"),
        Line = Color.Parse("#C3D2CF"),
        LineSoft = Color.Parse("#D8E2DF"),
        Accent = Color.Parse("#1B8D84"),
        AccentDark = Color.Parse("#147169"),
        OnAccent = Color.Parse("#FFFFFF"),
        Paper = Color.Parse("#10211F"),
        Muted = Color.Parse("#4C6360"),
        Dim = Color.Parse("#536D69"),
        Warm = Color.Parse("#9C6714"),
        Danger = Color.Parse("#B23A31"),
        DangerText = Color.Parse("#FFF6F4"),
        DangerSoft = Color.Parse("#9E3B33"),
        Hover = Color.FromArgb(20, 16, 33, 31),
        Selection = Color.FromArgb(40, 27, 141, 132),
        Gloss = Color.FromArgb(14, 16, 33, 31),
    };

    static readonly Dictionary<Color, IBrush> Brushes = new();

    static Palette current = Light;

    public static bool IsDark => current.Dark;

    public static void Use(Palette palette)
    {
        if (ReferenceEquals(palette, current)) return;
        current = palette;
        lock (Brushes) Brushes.Clear();
    }

    public static Color Panel => current.Panel;

    public static Color Surface => current.Surface;

    public static Color Field => current.Field;

    public static Color Line => current.Line;

    public static Color LineSoft => current.LineSoft;

    public static Color Accent => current.Accent;

    public static Color AccentDark => current.AccentDark;

    public static Color OnAccent => current.OnAccent;

    public static Color Paper => current.Paper;

    public static Color Muted => current.Muted;

    public static Color Dim => current.Dim;

    public static Color Warm => current.Warm;

    public static Color Danger => current.Danger;

    public static Color DangerText => current.DangerText;

    public static Color DangerSoft => current.DangerSoft;

    public static Color Hover => current.Hover;

    public static Color Selection => current.Selection;

    public static Color Gloss => current.Gloss;

    public static IBrush Brush(Color color)
    {
        lock (Brushes)
        {
            if (!Brushes.TryGetValue(color, out var brush))
            {
                brush = new ImmutableSolidColorBrush(color);
                Brushes[color] = brush;
            }
            return brush;
        }
    }

    public static IPen Pen(Color color, double thickness = 1.0)
    {
        return new ImmutablePen(new ImmutableSolidColorBrush(color), thickness);
    }

    public static Color Alpha(Color color, int alpha)
    {
        if (alpha < 0) alpha = 0;
        if (alpha > 255) alpha = 255;
        return Color.FromArgb((byte)alpha, color.R, color.G, color.B);
    }

    public static Color Lift(Color color, int amount)
    {
        return Color.FromArgb(
            color.A,
            (byte)Math.Min(255, color.R + amount),
            (byte)Math.Min(255, color.G + amount),
            (byte)Math.Min(255, color.B + amount));
    }

    public static Color Lower(Color color, int amount)
    {
        return Color.FromArgb(
            color.A,
            (byte)Math.Max(0, color.R - amount),
            (byte)Math.Max(0, color.G - amount),
            (byte)Math.Max(0, color.B - amount));
    }

    /// <summary>Moves a colour towards the highlight of the current theme, for hover states.</summary>
    public static Color Shift(Color color, int amount)
    {
        return current.Dark ? Lift(color, amount) : Lower(color, amount);
    }
}

/// <summary>A typeface plus the size it is used at, both in design units.</summary>
public sealed class UiFont
{
    public UiFont(string family, double size, bool bold)
    {
        Family = family;
        Size = size;
        Face = new Typeface(new FontFamily(family), FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal);
    }

    public string Family { get; }

    public double Size { get; }

    public Typeface Face { get; }
}

/// <summary>One set of fonts, rebuilt when the game language changes.</summary>
public sealed class FontSet
{
    public FontSet(string language)
    {
        var families = Strings.FontCandidates(language);
        var family = PickFamily(families) ?? FontManager.Current.DefaultFontFamily.Name;
        Family = family;
        Title = new UiFont(family, 16, true);
        Body = new UiFont(family, 13, false);
        Row = new UiFont(family, 13.5, false);
        Btn = new UiFont(family, 12, true);
        Meta = new UiFont(family, 11, false);
        Small = new UiFont(family, 11, true);
        Note = new UiFont(family, 11.5, false);
    }

    public string Family { get; }

    public UiFont Title { get; }

    public UiFont Body { get; }

    public UiFont Row { get; }

    public UiFont Btn { get; }

    public UiFont Meta { get; }

    public UiFont Small { get; }

    public UiFont Note { get; }

    static string? PickFamily(IEnumerable<string> candidates)
    {
        foreach (var name in candidates)
        {
            try
            {
                var family = new FontFamily(name);
                if (FontManager.Current.TryGetGlyphTypeface(new Typeface(family), out _)) return name;
            }
            catch (Exception)
            {
                // A missing family is not an error; try the next.
            }
        }
        return null;
    }
}
