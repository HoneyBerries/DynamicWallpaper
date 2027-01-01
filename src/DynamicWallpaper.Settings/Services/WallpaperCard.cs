using System.ComponentModel;
using DynamicWallpaper.Core;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace DynamicWallpaper.Settings.Services;

/// <summary>One tile in the library.</summary>
public sealed class WallpaperCard(LibraryItem item) : INotifyPropertyChanged
{
    ImageSource? thumbnail;

    public event PropertyChangedEventHandler? PropertyChanged;

    public LibraryItem Item { get; } = item;

    // Screen readers announce a tile by this.
    public override string ToString() => Item.Name;
    public string Name => Item.Name;

    public string Kind => WallpaperSource.Classify(Item.Source) switch
    {
        WallpaperKind.WebPage => "Web page",
        WallpaperKind.WebUrl => "Website",
        _ => "Video or picture",
    };

    public string Glyph => WallpaperSource.Classify(Item.Source) is WallpaperKind.Video ? "\uE714" : "\uE774";

    public ImageSource? Thumbnail
    {
        get => thumbnail;
        private set
        {
            thumbnail = value;
            PropertyChanged?.Invoke(this, new(nameof(Thumbnail)));
        }
    }

    public void Renamed() => PropertyChanged?.Invoke(this, new(nameof(Name)));

    /// <summary>Uses the preview File Explorer shows, or else the one a player saved.</summary>
    public async Task LoadThumbnail()
    {
        if (WallpaperSource.Classify(Item.Source) == WallpaperKind.Video && await LoadExplorerThumbnail()) return;
        var saved = AppPaths.ThumbnailFile(Item.Source);
        // A web page may also come with its own "preview.png".
        if (!File.Exists(saved) && WallpaperSource.Classify(Item.Source) == WallpaperKind.WebPage)
            saved = Path.Combine(Path.GetDirectoryName(Item.Source) ?? "", "preview.png");
        if (File.Exists(saved)) // A page's own preview can be large, so decode no more than a tile shows.
            Thumbnail = new BitmapImage { DecodePixelWidth = 320, UriSource = new Uri(Path.GetFullPath(saved)) };
    }

    async Task<bool> LoadExplorerThumbnail()
    {
        // Windows may still be making the preview the first time it is asked, so try a few times.
        for (int attempt = 1; attempt <= 4; attempt++)
        {
            try
            {
                var file = await StorageFile.GetFileFromPathAsync(Item.Source);
                using var preview = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 320);
                if (preview is null || preview.Type == ThumbnailType.Icon) return false;
                var image = new BitmapImage();
                await image.SetSourceAsync(preview);
                Thumbnail = image;
                return true;
            }
            catch (System.Runtime.InteropServices.COMException) when (attempt < 4)
            {
                await Task.Delay(400 * attempt);
            }
            catch (Exception e)
            {
                Log.Write(e.ToString());
                return false;
            }
        }
        return false;
    }
}
