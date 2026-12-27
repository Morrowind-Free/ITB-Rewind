using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Rewind.Desktop.Platform;

/// <summary>
/// Windows-only helpers: where the game window is, and a frame of it. Other platforms simply
/// report "not found"; the window still sizes itself from the screen.
/// </summary>
public static class WindowsGameWindow
{
    const int SrcCopy = 0x00CC0020;

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern bool GetClientRect(IntPtr hwnd, out Rect rect);

    delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr param);

    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumWindowsProc callback, IntPtr param);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [DllImport("user32.dll")]
    static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    static extern bool StretchBlt(IntPtr destination, int x, int y, int width, int height,
        IntPtr source, int sourceX, int sourceY, int sourceWidth, int sourceHeight, int rop);

    [StructLayout(LayoutKind.Sequential)]
    struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo
    {
        public BitmapInfoHeader Header;
        public uint Colors;
    }

    public static bool TryGetRect(out PixelRect rect)
    {
        rect = default;
        if (!OperatingSystem.IsWindows()) return false;

        var found = IntPtr.Zero;
        var area = 0;
        EnumWindowsProc callback = (hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd)) return true;
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0 || !IsGame(pid)) return true;
            if (!GetWindowRect(hwnd, out var box)) return true;
            var width = box.Right - box.Left;
            var height = box.Bottom - box.Top;
            if (width < 200 || height < 200) return true;
            if (width * height <= area) return true;
            area = width * height;
            found = hwnd;
            return true;
        };

        EnumWindows(callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        if (found == IntPtr.Zero) return false;
        if (!GetWindowRect(found, out var bounds)) return false;
        rect = new PixelRect(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
        return true;
    }

    static bool IsGame(uint pid)
    {
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return GameService.IsGameName(process.ProcessName);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Sample only the active game's client area. Never fall back to the desktop DC.</summary>
    public static byte[]? CapturePng()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (!IsGame(pid) || !GetClientRect(hwnd, out var rect)) return null;
        if (rect.Right < 200 || rect.Bottom < 200) return null;
        var scale = Math.Min(1, Math.Min(960.0 / rect.Right, 640.0 / rect.Bottom));
        var width = (int)(rect.Right * scale);
        var height = (int)(rect.Bottom * scale);
        var source = GetDC(hwnd);
        if (source == IntPtr.Zero) return null;
        var memory = IntPtr.Zero;
        var dib = IntPtr.Zero;
        var old = IntPtr.Zero;
        try
        {
            memory = CreateCompatibleDC(source);
            if (memory == IntPtr.Zero) return null;
            var info = new BitmapInfo
            {
                Header = new BitmapInfoHeader
                {
                    Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                    Width = width,
                    Height = -height,
                    Planes = 1,
                    BitCount = 32,
                },
            };
            dib = CreateDIBSection(memory, ref info, 0, out var bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) return null;
            old = SelectObject(memory, dib);
            if (old == IntPtr.Zero || !StretchBlt(memory, 0, 0, width, height, source, 0, 0,
                    rect.Right, rect.Bottom, SrcCopy) || GetForegroundWindow() != hwnd) return null;

            using var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96),
                PixelFormat.Bgra8888, AlphaFormat.Opaque);
            var visible = false;
            using (var frame = bitmap.Lock())
            {
                var row = new byte[width * 4];
                for (var y = 0; y < height; y++)
                {
                    Marshal.Copy(IntPtr.Add(bits, y * width * 4), row, 0, row.Length);
                    for (var x = 0; x < row.Length; x += 4)
                    {
                        visible |= (row[x] | row[x + 1] | row[x + 2]) != 0;
                        row[x + 3] = 255;
                    }
                    Marshal.Copy(row, 0, IntPtr.Add(frame.Address, y * frame.RowBytes), row.Length);
                }
            }
            if (!visible) return null;
            using var stream = new MemoryStream();
            bitmap.Save(stream);
            return stream.ToArray();
        }
        finally
        {
            if (old != IntPtr.Zero) SelectObject(memory, old);
            if (dib != IntPtr.Zero) DeleteObject(dib);
            if (memory != IntPtr.Zero) DeleteDC(memory);
            ReleaseDC(hwnd, source);
        }
    }
}
