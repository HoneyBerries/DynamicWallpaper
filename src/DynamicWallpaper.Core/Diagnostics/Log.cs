using System.Diagnostics;

namespace DynamicWallpaper.Core;

/// <summary>The log file of the running program. Writing it never throws.</summary>
public static class Log
{
    static readonly object Gate = new();

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DynamicWallpaper");

    /// <summary>Each program sharing the folder writes its own file.</summary>
    public static string FileName { get; set; } = "dynamicwallpaper.log";

    public static string FilePath => Path.Combine(Folder, FileName);

    public static void Write(string message)
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 1_000_000)
                    File.Move(FilePath, FilePath + ".old", true);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public static void OpenFolder()
    {
        Directory.CreateDirectory(Folder);
        Process.Start("explorer.exe", $"\"{Folder}\"")?.Dispose();
    }
}
