namespace DynamicWallpaper.WebPlayer;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 0) return;
        ApplicationConfiguration.Initialize();
        var profile = args.FirstOrDefault(a => a.StartsWith("--profile="))?[10..] ?? "default";
        Application.Run(new PlayerForm(args[0], profile, args.Contains("--mute"), args.Contains("--scripts"), args.Contains("--internet")));
    }
}
