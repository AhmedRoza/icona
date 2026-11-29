namespace FolderIcon;

// Puts a video into its own new folder (no visible name unless the invisible-name setting is off, then it is named after the video) whose icon is the chosen image.
// The video is moved, never copied.
public static class VideoFolder
{
    public static readonly string[] Extensions = [".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".flv", ".mpg", ".mpeg", ".3gp", ".ts"];
    public static bool IsSupported(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());
    public const string Filter = "Video|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.webm;*.m4v;*.flv;*.mpg;*.mpeg;*.3gp;*.ts";

    public static string Make(string video, byte[] ico, bool invisible = true)
    {
        video = Path.GetFullPath(video);
        if (!File.Exists(video) || !IsSupported(video)) throw new NotSupportedException("Choose a video file.");
        if ((File.GetAttributes(video) & FileAttributes.ReparsePoint) != 0) throw new IOException("Links are not supported. Choose the actual video file.");
        string parent = Path.GetDirectoryName(video)!;
        string folder = invisible ? FolderEngine.CreateInvisible(parent, ico) : FolderEngine.Create(parent, Path.GetFileName(video), ico);
        try { File.Move(video, Path.Combine(folder, Path.GetFileName(video))); }
        catch
        {
            try { FolderEngine.Reset(folder, false); if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); } catch { }
            throw;
        }
        return folder;
    }
}
