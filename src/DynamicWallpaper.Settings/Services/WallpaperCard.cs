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

    /// <summary>Uses the preview File Explorer shows, if it has one.</summary>
    public async Task LoadThumbnail()
    {
        // Windows may still be making the preview the first time it is asked, so try a few times.
        for (int attempt = 1; attempt <= 4; attempt++)
        {
            try
            {
                var file = await StorageFile.GetFileFromPathAsync(Item.Source);
                using var preview = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 320);
                if (preview is null || preview.Type == ThumbnailType.Icon) return;
                var image = new BitmapImage();
                await image.SetSourceAsync(preview);
                Thumbnail = image;
                return;
            }
            catch (System.Runtime.InteropServices.COMException) when (attempt < 4)
            {
                await Task.Delay(400 * attempt);
            }
            catch (Exception e)
            {
                Log.Write(e.ToString());
                return;
            }
        }
    }
}
