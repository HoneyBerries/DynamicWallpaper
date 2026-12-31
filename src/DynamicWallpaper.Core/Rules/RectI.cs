namespace DynamicWallpaper.Core;

/// <summary>Rectangle in screen pixels. Right and Bottom are exclusive.</summary>
public readonly record struct RectI(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);
    public int Height => Math.Max(0, Bottom - Top);
    /// <summary>The smallest rectangle holding both.</summary>
    public RectI Union(RectI other) => new(Math.Min(Left, other.Left), Math.Min(Top, other.Top),
        Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));

    public long Area => (long)Width * Height;

    public RectI Intersect(RectI o) => new(
        Math.Max(Left, o.Left), Math.Max(Top, o.Top),
        Math.Min(Right, o.Right), Math.Min(Bottom, o.Bottom));
}
