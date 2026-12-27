using System.Runtime.InteropServices;

namespace Rewind.Desktop.Platform;

/// <summary>
/// The program is built as a console binary so that a terminal waits for <c>rewind --list</c>.
/// When it starts as a window instead, the console it was given is dropped right away.
/// </summary>
public static class ConsoleWindow
{
    const int SwHide = 0;

    [DllImport("kernel32.dll")]
    static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll")]
    static extern bool FreeConsole();

    [DllImport("kernel32.dll")]
    static extern uint GetConsoleProcessList(uint[] processes, uint count);

    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr window, int command);

    public static void Detach()
    {
        if (!OperatingSystem.IsWindows()) return;

        var window = GetConsoleWindow();
        if (window == IntPtr.Zero) return;

        var buffer = new uint[2];
        var attached = GetConsoleProcessList(buffer, 2);
        if (attached <= 1) ShowWindow(window, SwHide);
        FreeConsole();
    }
}
