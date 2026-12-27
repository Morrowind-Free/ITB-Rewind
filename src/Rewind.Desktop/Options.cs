using System.Globalization;

namespace Rewind.Desktop;

/// <summary>Arguments shared by the window and the command line.</summary>
public sealed class Options
{
    public string Command = "";
    public string? Target;
    public string? Game;
    public string? SaveDir;
    public string? DataDir;
    public string? Profile;
    public bool Json;
    public bool All;
    public bool Force;
    public int Seconds;

    public static Options Parse(string[] args)
    {
        var options = new Options();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (!seen.Add(arg)) throw new RewindException("E_USAGE", "Duplicate argument: " + arg);
            var previous = options.Command;
            switch (arg)
            {
                case "--capture": options.Command = "capture"; break;
                case "--verify": options.Command = "verify"; break;
                case "--install": options.Command = "install"; break;
                case "--uninstall": options.Command = "uninstall"; break;
                case "--list": options.Command = "list"; break;
                case "--restore": options.Command = "restore"; options.Target = Next(args, ref i, arg); break;
                case "--watch": options.Command = "watch"; break;
                case "--paths": options.Command = "paths"; break;
                case "--self-test": options.Command = "self-test"; break;
                case "--version": options.Command = "version"; break;
                case "--help":
                case "-h":
                case "/?": options.Command = "help"; break;
                case "--game": options.Game = Next(args, ref i, arg); break;
                case "--save-dir": options.SaveDir = Next(args, ref i, arg); break;
                case "--data-dir": options.DataDir = Next(args, ref i, arg); break;
                case "--profile": options.Profile = Next(args, ref i, arg); break;
                case "--json": options.Json = true; break;
                case "--all": options.All = true; break;
                case "--force": options.Force = true; break;
                case "--seconds":
                    var value = Next(args, ref i, arg);
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) || seconds < 0)
                        throw new RewindException("E_USAGE", "--seconds needs a whole number");
                    options.Seconds = seconds;
                    break;
                default:
                    throw new RewindException("E_USAGE", "Unknown argument: " + arg);
            }
            if (previous.Length > 0 && previous != options.Command)
                throw new RewindException("E_USAGE", "Specify only one command");
        }

        if (options.Force && options.Command is not ("install" or "restore")
            || options.Json && options.Command is not ("list" or "watch" or "capture" or "verify")
            || options.All && options.Command != "list"
            || seen.Contains("--seconds") && options.Command != "watch"
            || options.Profile != null && options.Command is not ("list" or "capture" or "verify"))
            throw new RewindException("E_USAGE", "Option does not apply to this command. See --help.");
        if (options.Command.Length == 0) options.Command = "help";
        return options;
    }

    static string Next(string[] args, ref int index, string name)
    {
        if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1])
            || args[index + 1].StartsWith("--", StringComparison.Ordinal) || args[index + 1] is "-h" or "/?")
            throw new RewindException("E_USAGE", name + " needs a value");
        return args[++index];
    }
}
