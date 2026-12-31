namespace DynamicWallpaper.Core;

public static class PlaylistRotation
{
    /// <summary>The item to show after <paramref name="current"/>. Shuffle never repeats it straight away.</summary>
    public static string? Next(IReadOnlyList<string> items, string? current, bool shuffle, Random random)
    {
        if (items.Count == 0) return null;
        int index = -1;
        for (int i = 0; i < items.Count && index < 0; i++)
            if (string.Equals(items[i], current, StringComparison.OrdinalIgnoreCase)) index = i;
        if (!shuffle || items.Count == 1) return items[(index + 1) % items.Count];
        if (index < 0) return items[random.Next(items.Count)];
        int pick = random.Next(items.Count - 1);
        return items[pick >= index ? pick + 1 : pick];
    }
}
