using System.Globalization;
using System.Text;

namespace Rewind;

/// <summary>Window size, dimming, theme and position, kept in <c>window-ui.txt</c> next to the data.</summary>
public sealed class UiState
{
    public double Opacity = 1.0;

    public double Scale = 1.0;

    public bool Dark;

    public bool Screenshots;
    public bool AutoCapture = true;
    public int RetentionDays;

    public int X = int.MinValue;

    public int Y = int.MinValue;

    public double RelativeX = double.NaN;

    public double RelativeY = double.NaN;

    public static UiState Load(string path)
    {
        var state = new UiState();
        try
        {
            if (!File.Exists(path)) return state;
            var text = File.ReadAllText(path, Encoding.UTF8);
            var rx = Number(text, "rx");
            var ry = Number(text, "ry");
            if (!double.IsNaN(rx) && !double.IsNaN(ry))
            {
                state.RelativeX = rx;
                state.RelativeY = ry;
            }
            var alpha = (int)Number(text, "alpha");
            if (alpha >= 40 && alpha <= 100) state.Opacity = alpha / 100.0;
            var font = (int)Number(text, "font");
            if (font >= 85 && font <= 135) state.Scale = font / 100.0;
            state.AutoCapture = Word(text, "auto") != "off";
            state.RetentionDays = Word(text, "retention") switch { "30" => 30, "90" => 90, _ => 0 };
            state.Screenshots = Word(text, "screenshots") == "on";
            state.Dark = Word(text, "theme") == "dark";
            var x = Number(text, "x");
            var y = Number(text, "y");
            if (!double.IsNaN(x) && !double.IsNaN(y))
            {
                state.X = (int)x;
                state.Y = (int)y;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        return state;
    }

    public bool Save(string path)
    {
        var text = new StringBuilder();
        if (!double.IsNaN(RelativeX) && !double.IsNaN(RelativeY))
        {
            text.Append("rx=").Append(RelativeX.ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            text.Append("ry=").Append(RelativeY.ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
        }
        if (X != int.MinValue && Y != int.MinValue)
        {
            text.Append("x=").Append(X.ToString(CultureInfo.InvariantCulture)).Append('\n');
            text.Append("y=").Append(Y.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
        text.Append("alpha=").Append((int)Math.Round(Opacity * 100)).Append('\n');
        text.Append("font=").Append((int)Math.Round(Scale * 100)).Append('\n');
        text.Append("auto=").Append(AutoCapture ? "on" : "off").Append('\n');
        text.Append("retention=").Append(RetentionDays.ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("screenshots=").Append(Screenshots ? "on" : "off").Append('\n');
        text.Append("theme=").Append(Dark ? "dark" : "light").Append('\n');
        try
        {
            FileUpdate.WriteText(path, text.ToString());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("Could not save preferences: " + ex.Message, "window");
            return false;
        }
    }

    static double Number(string text, string key)
    {
        // Only keys at the start of a line: "x=" would otherwise match the x in "rx=".
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (!line.StartsWith(key + "=", StringComparison.Ordinal)) continue;
            return double.TryParse(line[(key.Length + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value
                : double.NaN;
        }
        return double.NaN;
    }

    static string Word(string text, string key)
    {
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (!line.StartsWith(key + "=", StringComparison.Ordinal)) continue;
            return line[(key.Length + 1)..].Trim();
        }
        return "";
    }
}
