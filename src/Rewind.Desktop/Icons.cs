using Avalonia;
using Avalonia.Media;

namespace Rewind.Desktop;

/// <summary>A rectangle in design units; the layout code stays integer based like the original.</summary>
public readonly record struct Box(int X, int Y, int W, int H)
{
    public int Right => X + W;

    public int Bottom => Y + H;

    public Rect Rect => new(X, Y, W, H);

    public bool Contains(Point point) => point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;

    public Box Inflate(int by) => new(X - by, Y - by, W + by * 2, H + by * 2);

    public Box Offset(int dx, int dy) => new(X + dx, Y + dy, W, H);
}

public enum IconKind
{
    Search,
    Down,
    History,
    Settings,
    Close,
    Back,
    Left,
    Right,
    Person,
    Lock,
    Warning,
    Error,
}

/// <summary>Line icons drawn from primitives, so no glyph font is needed on any platform.</summary>
public static class Icons
{
    public static void Draw(DrawingContext context, IconKind kind, Box box, Color color, double thickness = 1.4)
    {
        var pen = Skin.Pen(color, thickness);
        var s = Math.Min(box.W > 0 ? box.W : 0, box.H > 0 ? box.H : 0);
        if (s <= 2) return;
        var left = box.X + (box.W - s) / 2.0;
        var top = box.Y + (box.H - s) / 2.0;

        double X(double part) => left + s * part;
        double Y(double part) => top + s * part;

        switch (kind)
        {
            case IconKind.Search:
                context.DrawEllipse(null, pen, new Point(X(.44), Y(.44)), s * .2, s * .2);
                context.DrawLine(pen, new Point(X(.59), Y(.59)), new Point(X(.77), Y(.77)));
                break;
            case IconKind.Down:
                context.DrawLine(pen, new Point(X(.25), Y(.4)), new Point(X(.5), Y(.65)));
                context.DrawLine(pen, new Point(X(.5), Y(.65)), new Point(X(.75), Y(.4)));
                break;
            case IconKind.Close:
                context.DrawLine(pen, new Point(X(0.32), Y(0.32)), new Point(X(0.68), Y(0.68)));
                context.DrawLine(pen, new Point(X(0.68), Y(0.32)), new Point(X(0.32), Y(0.68)));
                break;

            case IconKind.Back:
            case IconKind.Left:
                context.DrawLine(pen, new Point(X(0.62), Y(0.28)), new Point(X(0.38), Y(0.5)));
                context.DrawLine(pen, new Point(X(0.38), Y(0.5)), new Point(X(0.62), Y(0.72)));
                break;

            case IconKind.Right:
                context.DrawLine(pen, new Point(X(0.38), Y(0.28)), new Point(X(0.62), Y(0.5)));
                context.DrawLine(pen, new Point(X(0.62), Y(0.5)), new Point(X(0.38), Y(0.72)));
                break;

            case IconKind.Person:
                context.DrawEllipse(null, pen, new Point(X(0.5), Y(0.35)), s * 0.12, s * 0.12);
                context.DrawGeometry(null, pen, Arc(
                    new Point(X(0.24), Y(0.78)),
                    new Point(X(0.76), Y(0.78)),
                    new Size(s * 0.28, s * 0.28),
                    SweepDirection.Clockwise));
                break;

            case IconKind.History:
                context.DrawEllipse(null, pen, new Point(X(0.5), Y(0.5)), s * 0.33, s * 0.33);
                context.DrawLine(pen, new Point(X(0.5), Y(0.5)), new Point(X(0.5), Y(0.29)));
                context.DrawLine(pen, new Point(X(0.5), Y(0.5)), new Point(X(0.68), Y(0.56)));
                break;

            case IconKind.Settings:
                Slider(context, pen, X(0.2), X(0.8), Y(0.3), X(0.66));
                Slider(context, pen, X(0.2), X(0.8), Y(0.5), X(0.36));
                Slider(context, pen, X(0.2), X(0.8), Y(0.7), X(0.56));
                break;

            case IconKind.Lock:
                context.DrawRectangle(null, pen, new RoundedRect(new Rect(X(0.3), Y(0.47), s * 0.4, s * 0.33), s * 0.06));
                context.DrawGeometry(null, pen, Arc(
                    new Point(X(0.39), Y(0.47)),
                    new Point(X(0.61), Y(0.47)),
                    new Size(s * 0.11, s * 0.11),
                    SweepDirection.Clockwise));
                break;

            case IconKind.Warning:
                {
                    var geometry = new StreamGeometry();
                    using (var c = geometry.Open())
                    {
                        c.BeginFigure(new Point(X(0.5), Y(0.22)), false);
                        c.LineTo(new Point(X(0.82), Y(0.78)));
                        c.LineTo(new Point(X(0.18), Y(0.78)));
                        c.EndFigure(true);
                    }
                    context.DrawGeometry(null, pen, geometry);
                    context.DrawLine(pen, new Point(X(0.5), Y(0.42)), new Point(X(0.5), Y(0.6)));
                    context.DrawEllipse(Skin.Brush(color), null, new Point(X(0.5), Y(0.7)), thickness * 0.7, thickness * 0.7);
                    break;
                }

            case IconKind.Error:
                context.DrawEllipse(null, pen, new Point(X(0.5), Y(0.5)), s * 0.33, s * 0.33);
                context.DrawLine(pen, new Point(X(0.5), Y(0.33)), new Point(X(0.5), Y(0.55)));
                context.DrawEllipse(Skin.Brush(color), null, new Point(X(0.5), Y(0.68)), thickness * 0.7, thickness * 0.7);
                break;
        }
    }

    static void Slider(DrawingContext context, IPen pen, double from, double to, double y, double knob)
    {
        context.DrawLine(pen, new Point(from, y), new Point(to, y));
        context.DrawEllipse(Skin.Brush(Skin.Panel), pen, new Point(knob, y), 1.9, 1.9);
    }

    static StreamGeometry Arc(Point start, Point end, Size radius, SweepDirection direction)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(start, false);
            context.ArcTo(end, radius, 0, false, direction);
            context.EndFigure(false);
        }
        return geometry;
    }
}
