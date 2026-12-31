namespace DynamicWallpaper.Core;

public enum CommandKind { Open, Set, Pause, Resume, TogglePause, Mute, Unmute, Next, Quit }

/// <summary>Something asked of the running app from the command line. Monitor 0 means all of them.</summary>
public sealed record AppCommand(CommandKind Kind, string? Source = null, int Monitor = 0)
{
    /// <summary>The command in the arguments, or null if they hold none.</summary>
    public static AppCommand? Parse(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count; i++)
        {
            CommandKind? kind = args[i].ToLowerInvariant() switch
            {
                "--set" => CommandKind.Set,
                "--pause" => CommandKind.Pause,
                "--resume" => CommandKind.Resume,
                "--toggle" => CommandKind.TogglePause,
                "--mute" => CommandKind.Mute,
                "--unmute" => CommandKind.Unmute,
                "--next" => CommandKind.Next,
                "--quit" => CommandKind.Quit,
                _ => null,
            };
            if (kind is null) continue;
            return kind == CommandKind.Set ? ParseSet(args, i + 1) : new(kind.Value);
        }
        return null;
    }

    static AppCommand? ParseSet(IReadOnlyList<string> args, int at)
    {
        if (at >= args.Count || string.IsNullOrWhiteSpace(args[at])) return null;
        var source = args[at];
        try
        {
            // The running app has its own current folder, so a relative path is resolved here.
            if (WallpaperSource.Classify(source) != WallpaperKind.WebUrl) source = Path.GetFullPath(source);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return null; }

        int monitor = 0;
        for (int i = 0; i + 1 < args.Count; i++)
            if (args[i].Equals("--monitor", StringComparison.OrdinalIgnoreCase) && int.TryParse(args[i + 1], out var n)) monitor = n;
        return new(CommandKind.Set, source, monitor);
    }
}
