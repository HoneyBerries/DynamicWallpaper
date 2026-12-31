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

    /// <summary>The smallest rectangle holding both.</summary>
    public RectI Union(RectI o) => new(
        Math.Min(Left, o.Left), Math.Min(Top, o.Top),
        Math.Max(Right, o.Right), Math.Max(Bottom, o.Bottom));
}
