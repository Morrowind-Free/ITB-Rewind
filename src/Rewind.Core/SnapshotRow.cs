using System.Globalization;

namespace Rewind;

/// <summary>One kept step, as the list shows it.</summary>
public sealed class SnapshotRow
{
    public string Id = "";
    public string Path = "";
    public string Profile = "";
    public string Label = "";
    public string Note = "";
    public string Captured = "";
    public DateTime When = DateTime.MinValue;
    public string Group = "keep";
    public bool Protect;
    public string Run = "";
    public string Kind = "manual";
    public string Slot = "";
    public string Hash = "";
    public string RecycleAfter = "";
    public string RecycleReason = "";
    public int? Network;
    public int? NetworkMax;
    public int? Damage;
    public int? MechHp;
    public int? EnemyHp;
    public int? Island;
    public int? Turn;
    public string Name = "";
    public int? Actions;
    public string Mark = "";
    public string ParentId = "";
    public string Mission = "";
    public int? Region;
    public bool NoActiveRun;
    public bool Rotated;
    public bool Manual;
    public bool Automatic;
    public string FilesHash = "";
    public SaveHealth Health;
    public string Issue = "";
    public bool Current;
    public string Branch = "";

    public bool IsRecycled => Group == "recycle";

    public bool IsPinned => Manual || Protect || Note.Length > 0;

    /// <summary>Battles are written to disk by the game; menus and shops may only exist in memory.</summary>
    public bool IsOnDisk => SaveNode.IsBattleKind(Kind);

    public string Directory => Path;

    public static DateTime ParseCaptured(string text)
    {
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var when))
            return when;
        if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal, out when))
            return when;
        return DateTime.MinValue;
    }
}
