namespace DynamicWallpaper.Core;

/// <summary>Rectangle in screen pixels. Right and Bottom are exclusive.</summary>
public readonly record struct RectI(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);
    public int Height => Math.Max(0, Bottom - Top);
    public long Area => (long)Width * Height;

    public RectI Intersect(RectI o) => new(
        Math.Max(Left, o.Left), Math.Max(Top, o.Top),
        Math.Min(Right, o.Right), Math.Min(Bottom, o.Bottom));
}

public static class Coverage
{
    /// <summary>Fraction (0..1) of the screen area hidden by the union of the windows.</summary>
    public static double CoveredFraction(RectI screen, IEnumerable<RectI> windows)
    {
        if (screen.Area == 0) return 0;
        var clipped = windows.Select(w => w.Intersect(screen)).Where(r => r.Area > 0).ToList();
        if (clipped.Count == 0) return 0;

        // Cut the screen into grid cells along every window edge, then add up the covered cells.
        var xs = clipped.SelectMany(r => new[] { r.Left, r.Right }).Distinct().Order().ToArray();
        var ys = clipped.SelectMany(r => new[] { r.Top, r.Bottom }).Distinct().Order().ToArray();
        long covered = 0;
        for (int i = 0; i + 1 < xs.Length; i++)
            for (int j = 0; j + 1 < ys.Length; j++)
                if (clipped.Any(r => r.Left <= xs[i] && r.Right >= xs[i + 1] && r.Top <= ys[j] && r.Bottom >= ys[j + 1]))
                    covered += (long)(xs[i + 1] - xs[i]) * (ys[j + 1] - ys[j]);
        return (double)covered / screen.Area;
    }
}
