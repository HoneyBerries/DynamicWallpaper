namespace DynamicWallpaper.Core;

public static class AppRules
{
    /// <summary>Process names are compared without ".exe" and without regard to case.</summary>
    public static string Clean(string name)
    {
        name = Path.GetFileName(name.Trim().Trim('"').Replace('\\', '/'));
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    public static bool Matches(IEnumerable<AppRule> rules, IReadOnlySet<string> running, string focused) =>
        rules.Any(r => r.OnlyWhenFocused
            ? string.Equals(Clean(r.Process), focused, StringComparison.OrdinalIgnoreCase)
            : running.Contains(Clean(r.Process)));
}
