namespace DynamicWallpaper.WebPlayer;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 0) return;
        ApplicationConfiguration.Initialize();
        string? Value(string name) => args.FirstOrDefault(a => a.StartsWith(name))?[name.Length..];
        Application.Run(new PlayerForm(args[0], Value("--profile=") ?? "default", Value("--thumbnail="),
            media: args.Contains("--media"), sound: args.Contains("--sound"), args.Contains("--mute"), args.Contains("--scripts"), args.Contains("--internet")));
    }
}
