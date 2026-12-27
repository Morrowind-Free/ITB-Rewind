using System.Reflection;
using System.Text;

namespace Rewind;

/// <summary>The Lua files baked into the binary, so a portable build is one file.</summary>
public static class ModPayload
{
    public const string ScriptsResource = "mod/scripts/init.lua";
    public const string GameResource = "mod/game/log.lua";

    public static string EntryMark => "mods/rewind/scripts/init.lua";

    public static byte[] Read(string resource)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
                           ?? throw new RewindException("E_PAYLOAD", "Missing embedded file: " + resource);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    public static string InitLua => Encoding.UTF8.GetString(Read(ScriptsResource));

    public static string LogLua => Encoding.UTF8.GetString(Read(GameResource));
}
