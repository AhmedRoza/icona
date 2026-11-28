using System.Drawing.Imaging;
using TagLib;

namespace FolderIcon;

public sealed class AudioInfo
{
    public string Title = "", Artist = "", Album = "", Lyrics = "";
    public uint Year;
    public byte[]? Cover;          // image bytes (jpeg/png) as stored in the file
    public string? CoverMime;
}

// Reads and writes song tags (title, artist, album, year, cover, lyrics) inside the audio file itself.
// The audio stream is never touched. Writing goes to a temporary copy first, then replaces the original,
// so a failure can never leave the song half-written.
public static class AudioTags
{
    public static readonly string[] Extensions = [".mp3", ".m4a", ".flac", ".ogg", ".opus", ".wma"];
    public const string Filter = "Songs|*.mp3;*.m4a;*.flac;*.ogg;*.opus;*.wma";
    public static bool IsSupported(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static AudioInfo Read(string path)
    {
        using var f = TagLib.File.Create(path);
        var t = f.Tag; var info = new AudioInfo { Title = t.Title ?? "", Artist = t.FirstPerformer ?? t.FirstAlbumArtist ?? "", Album = t.Album ?? "", Year = t.Year, Lyrics = t.Lyrics ?? "" };
        var pic = t.Pictures.FirstOrDefault(p => p.Type == PictureType.FrontCover) ?? t.Pictures.FirstOrDefault();
        if (pic != null) { info.Cover = pic.Data.Data; info.CoverMime = pic.MimeType; }
        return info;
    }

    // Image file -> bytes to embed. JPG and PNG are embedded exactly as they are; other formats become JPEG.
    public static (byte[] data, string mime) PrepareCover(string imagePath)
    {
        string ext = Path.GetExtension(imagePath).ToLowerInvariant();
        if (new FileInfo(imagePath).Length > 32L * 1024 * 1024) throw new InvalidDataException("Cover image is too large (max 32 MB).");
        byte[] raw = System.IO.File.ReadAllBytes(imagePath);
        if (ext is ".jpg" or ".jpeg") { using var ms = new MemoryStream(raw); using var check = Image.FromStream(ms); return (raw, "image/jpeg"); }
        if (ext == ".png") { using var ms = new MemoryStream(raw); using var check = Image.FromStream(ms); return (raw, "image/png"); }
        if (!ImageConverter.IsSupported(imagePath) || ext is ".ico" or ".exe" or ".dll") throw new InvalidDataException("Use a JPG, PNG or WEBP image.");
        using var bmp = ImageConverter.LoadForCover(imagePath);
        using var outMs = new MemoryStream();
        var enc = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg");
        using var ep = new EncoderParameters(1); ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);
        using var flat = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(flat)) { g.Clear(Color.White); g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height); }
        flat.Save(outMs, enc, ep);
        return (outMs.ToArray(), "image/jpeg");
    }

    public static string ReadTextFile(string path)
    {
        if (new FileInfo(path).Length > 2L * 1024 * 1024) throw new InvalidDataException("Lyrics file is too large (max 2 MB).");
        return FolderEngine.DecodeIni(System.IO.File.ReadAllBytes(path)).TrimStart('\uFEFF');
    }

    // removeCover: delete the picture. cover: new picture (null = leave as is).
    public static void Write(string path, AudioInfo info, bool removeCover, bool keepBackup)
    {
        path = Path.GetFullPath(path);
        if (!System.IO.File.Exists(path) || !IsSupported(path)) throw new InvalidDataException("Choose a supported song file.");
        if ((System.IO.File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Links are not supported. Choose the actual file.");
        string dir = Path.GetDirectoryName(path)!;
        string temp = Path.Combine(dir, "." + Path.GetFileNameWithoutExtension(path) + "." + Guid.NewGuid().ToString("N")[..8] + ".icona-tmp" + Path.GetExtension(path));
        FileAttributes attrs = System.IO.File.GetAttributes(path);
        try
        {
            System.IO.File.Copy(path, temp, false);
            System.IO.File.SetAttributes(temp, FileAttributes.Normal);
            using (var f = TagLib.File.Create(temp))
            {
                var t = f.Tag;
                t.Title = Nz(info.Title); t.Performers = Nz(info.Artist) == null ? Array.Empty<string>() : new[] { info.Artist.Trim() };
                t.Album = Nz(info.Album); t.Year = info.Year; t.Lyrics = Nz(info.Lyrics);
                if (removeCover) t.Pictures = Array.Empty<IPicture>();
                else if (info.Cover != null)
                {
                    var pic = new Picture(new ByteVector(info.Cover)) { Type = PictureType.FrontCover, MimeType = info.CoverMime ?? "image/jpeg", Description = "Cover" };
                    t.Pictures = new IPicture[] { pic };
                }
                f.Save();
            }
            // verify the temp copy really carries what we wrote before replacing the original
            var back = Read(temp);
            if (!string.Equals(back.Title, info.Title.Trim(), StringComparison.Ordinal) && !(string.IsNullOrWhiteSpace(info.Title) && string.IsNullOrEmpty(back.Title))) throw new IOException("Verification failed: title was not saved.");
            if (!removeCover && info.Cover != null && (back.Cover == null || !back.Cover.SequenceEqual(info.Cover))) throw new IOException("Verification failed: cover was not saved.");
            if (!string.IsNullOrWhiteSpace(info.Lyrics) && string.IsNullOrWhiteSpace(back.Lyrics)) throw new IOException("Verification failed: lyrics were not saved.");
            string? bak = null;
            if (keepBackup) { bak = path + ".bak"; for (int i = 2; System.IO.File.Exists(bak); i++) bak = path + $".bak{i}"; System.IO.File.Copy(path, bak, false); }
            System.IO.File.SetAttributes(path, FileAttributes.Normal);
            System.IO.File.Move(temp, path, true);
            System.IO.File.SetAttributes(path, attrs);
        }
        finally { try { if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp); } catch { } }
    }
    static string? Nz(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
