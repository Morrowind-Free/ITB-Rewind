using System.Globalization;
using System.Text;

namespace Rewind;

/// <summary>
/// One append-only log file shared by the game scripts, the window and the tools.
/// Lines look like <c>yyyy-MM-dd HH:mm:ss LEVEL source message</c>.
/// </summary>
public sealed class LogFile
{
    readonly object gate = new();

    string last = "";
    DateTime lastAt = DateTime.MinValue;

    public LogFile(string directory)
    {
        Directory.CreateDirectory(directory);
        Path = System.IO.Path.Combine(directory, "log.txt");
    }

    public string Path { get; }

    public void Write(string level, string source, string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        message = message.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (message.Length == 0) return;

        lock (gate)
        {
            if (message == last && (DateTime.UtcNow - lastAt).TotalSeconds < 30) return;
            last = message;
            lastAt = DateTime.UtcNow;

            var head = message;
            var rest = "";
            var cut = message.IndexOf('\n');
            if (cut >= 0)
            {
                head = message[..cut];
                rest = message[(cut + 1)..];
            }
            if (head.Length > 500) head = head[..500];

            var line = string.Format(
                CultureInfo.InvariantCulture,
                "{0} {1,-5} {2,-8} {3}\n",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                level,
                source,
                head);
            if (rest.Length > 0) line += "  " + rest.Replace("\n", "\n  ") + "\n";

            var bytes = new UTF8Encoding(false).GetBytes(line);
            for (var attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    Trim();
                    using var stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    stream.Write(bytes, 0, bytes.Length);
                    return;
                }
                catch (IOException)
                {
                    Thread.Sleep(20);
                }
                catch (UnauthorizedAccessException)
                {
                    return;
                }
            }
        }
    }

    void Trim()
    {
        var info = new FileInfo(Path);
        if (!info.Exists || info.Length <= RewindInfo.LogMaxBytes) return;
        using var stream = new FileStream(Path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        if (stream.Length <= RewindInfo.LogKeepBytes) return;
        stream.Seek(-RewindInfo.LogKeepBytes, SeekOrigin.End);
        var buffer = new byte[RewindInfo.LogKeepBytes];
        var read = stream.Read(buffer, 0, buffer.Length);
        var encoding = new UTF8Encoding(false);
        var tail = encoding.GetString(buffer, 0, read);
        var cut = tail.IndexOf('\n');
        if (cut >= 0) tail = tail[(cut + 1)..];
        var kept = encoding.GetBytes(tail);
        stream.SetLength(0);
        stream.Seek(0, SeekOrigin.Begin);
        stream.Write(kept, 0, kept.Length);
    }
}

/// <summary>Process-wide log facade. Tests point it at a temporary directory.</summary>
public static class Log
{
    static LogFile? current;

    public static string? Path => current?.Path;

    public static void Open(string directory)
    {
        current = new LogFile(directory);
    }

    public static void Use(LogFile file) => current = file;

    public static void Info(string message, string source = "app") => Write("INFO", source, message);

    public static void Warn(string message, string source = "app") => Write("WARN", source, message);

    public static void Error(string message, string source = "app") => Write("ERROR", source, message);

    public static void Write(string level, string source, string message)
    {
        try
        {
            current?.Write(level, source, message);
        }
        catch (Exception)
        {
            // Logging must never take the caller down.
        }
    }
}
