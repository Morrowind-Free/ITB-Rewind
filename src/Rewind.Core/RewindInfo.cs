namespace Rewind;

/// <summary>Facts about the application that other layers share.</summary>
public static class RewindInfo
{
    public const string Name = "Rewind";

    /// <summary>The mod id the game sees in <c>mods/rewind/scripts/init.lua</c>.</summary>
    public const string ModId = "rewind";

    public const string Author = "Morrowind_科学家@B站";

    /// <summary>The game build the save format was checked against.</summary>
    public const string TestedGameVersion = "1.2.93";

    /// <summary>How many restore backups are kept per profile.</summary>
    public const int BackupKeep = 5;

    public const int NoteMaxLength = 200;

    public const int LogMaxBytes = 512 * 1024;

    public const int LogKeepBytes = 256 * 1024;

    public static string Version =>
        typeof(RewindInfo).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
}
