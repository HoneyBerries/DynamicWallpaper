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

    /// <summary>Uses the same preview picture File Explorer shows. Web pages keep their icon.</summary>
    public async Task LoadThumbnail()
    {
        if (WallpaperSource.Classify(Item.Source) != WallpaperKind.Video) return;
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(Item.Source);
            using var preview = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 320);
            if (preview is null || preview.Type == ThumbnailType.Icon) return;
            var image = new BitmapImage();
            await image.SetSourceAsync(preview);
            Thumbnail = image;
        }
        catch (Exception e) { ErrorLog.Write(e); }
    }
}
