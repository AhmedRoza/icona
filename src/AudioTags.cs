using System.Drawing.Imaging;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TagLib;
using TagLib.Id3v2;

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
        if (string.IsNullOrWhiteSpace(info.Lyrics)) info.Lyrics = SyltToLrc(f) ?? "";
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

    // ---- lyrics: SRT / VTT / LRC / plain text. Synced files are kept with every timing (stored as LRC text). ----
    static readonly Regex LrcTag = new(@"^\s*(\[\d{1,3}:\d{2}(?:[.:]\d{1,3})?\])+", RegexOptions.Compiled);
    static readonly Regex LrcStamp = new(@"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
    static readonly Regex CueTime = new(@"(?:(\d{1,2}):)?(\d{1,2}):(\d{2})[,.](\d{1,3})\s*-->\s*(?:(\d{1,2}):)?(\d{1,2}):(\d{2})[,.](\d{1,3})", RegexOptions.Compiled);
    public static bool IsSynced(string text) => text.Replace("\r\n", "\n").Split('\n').Any(l => LrcTag.IsMatch(l));
    static long Ms(string h, string m, string s, string f) => ((h.Length == 0 ? 0 : long.Parse(h)) * 3600 + long.Parse(m) * 60 + long.Parse(s)) * 1000 + long.Parse(f.PadRight(3, '0')[..3]);
    static string Stamp(long ms) { long cs = (ms + 5) / 10; return $"[{cs / 6000:00}:{cs / 100 % 60:00}.{cs % 100:00}]"; }
    // Turns SRT or WebVTT cues into LRC lines: one [mm:ss.xx] stamp per line, plus an empty stamp where a cue ends so the line clears on time.
    public static string SrtToLrc(string srt)
    {
        var cues = new List<(long start, long end, string[] lines)>();
        foreach (var block in Regex.Split(srt.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('\uFEFF'), @"\n\s*\n"))
        {
            var ls = block.Split('\n'); int k = Array.FindIndex(ls, l => l.Contains("-->")); if (k < 0) continue;
            var m = CueTime.Match(ls[k]); if (!m.Success) continue;
            long s = Ms(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value), e = Ms(m.Groups[5].Value, m.Groups[6].Value, m.Groups[7].Value, m.Groups[8].Value);
            var text = ls.Skip(k + 1).Select(l => Regex.Replace(Regex.Replace(l, "<[^>]+>", ""), @"\{\\[^}]*\}", "").Trim()).Where(l => l.Length > 0).ToArray();
            if (text.Length > 0) cues.Add((s, Math.Max(e, s), text));
        }
        cues = cues.OrderBy(c => c.start).ToList();
        if (cues.Count == 0) throw new InvalidDataException("No timed lines were found in this subtitle file.");
        var sb = new StringBuilder();
        for (int i = 0; i < cues.Count; i++)
        {
            foreach (var l in cues[i].lines) sb.Append(Stamp(cues[i].start)).Append(l).Append('\n');
            if (i == cues.Count - 1 || cues[i + 1].start > cues[i].end + 50) sb.Append(Stamp(cues[i].end)).Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }
    // Reads a lyrics file (.srt .vtt .lrc .txt). Timed files come back as LRC text with all timings kept.
    public static string LyricsFromFile(string path)
    {
        string text = ReadTextFile(path).Replace("\r\n", "\n");
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".srt" or ".vtt" || (!IsSynced(text) && CueTime.IsMatch(text))) return SrtToLrc(text);
        return text;
    }
    public static readonly string[] LyricsExtensions = [".srt", ".lrc", ".vtt", ".txt"];
    public static List<(long ms, string text)> ParseLrc(string lrc)
    {
        var list = new List<(long, string)>();
        foreach (var line in lrc.Replace("\r\n", "\n").Split('\n'))
        {
            var stamps = LrcStamp.Matches(line); if (stamps.Count == 0 || !LrcTag.IsMatch(line)) continue;
            string text = LrcStamp.Replace(line, "").Trim();
            foreach (Match s in stamps) list.Add((long.Parse(s.Groups[1].Value) * 60000 + long.Parse(s.Groups[2].Value) * 1000 + (s.Groups[3].Success ? long.Parse(s.Groups[3].Value.PadRight(3, '0')[..3]) : 0), text));
        }
        return list.OrderBy(x => x.Item1).ToList();
    }
    static string? SyltToLrc(TagLib.File f)
    {
        try
        {
            if (f.GetTag(TagTypes.Id3v2, false) is not TagLib.Id3v2.Tag id3) return null;
            var fr = id3.GetFrames<SynchronisedLyricsFrame>().FirstOrDefault(); if (fr == null || fr.Text.Length == 0) return null;
            return string.Join("\n", fr.Text.OrderBy(x => x.Time).Select(x => Stamp(x.Time) + x.Text.Trim()));
        }
        catch { return null; }
    }
    static void WriteSylt(TagLib.File f, string? lyrics)
    {
        if (f.GetTag(TagTypes.Id3v2, false) is not TagLib.Id3v2.Tag id3) return;
        foreach (var old in id3.GetFrames<SynchronisedLyricsFrame>().ToArray()) id3.RemoveFrame(old);
        if (string.IsNullOrWhiteSpace(lyrics) || !IsSynced(lyrics)) return;
        var lines = ParseLrc(lyrics); while (lines.Count > 0 && lines[^1].text.Length == 0) lines.RemoveAt(lines.Count - 1); // a closing blank stamp adds nothing in SYLT
        if (lines.Count == 0) return;
        var frame = new SynchronisedLyricsFrame("lyrics", "xxx", SynchedTextType.Lyrics, StringType.UTF8) { Format = TimestampFormat.AbsoluteMilliseconds };
        frame.Text = lines.Select(l => new SynchedText(l.ms, l.text)).ToArray();
        id3.AddFrame(frame);
    }

    public static string ReadTextFile(string path)
    {
        if (new FileInfo(path).Length > 2L * 1024 * 1024) throw new InvalidDataException("Lyrics file is too large (max 2 MB).");
        return FolderEngine.DecodeIni(System.IO.File.ReadAllBytes(path)).TrimStart('\uFEFF');
    }

    // removeCover: delete the picture. Synced (LRC) lyrics are also written as a true synchronised-lyrics frame in MP3 files.
    public static void Write(string path, AudioInfo info, bool removeCover)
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
                WriteSylt(f, info.Lyrics);
                f.Save();
            }
            // verify the temp copy really carries what we wrote before replacing the original
            var back = Read(temp);
            if (!string.Equals(back.Title, info.Title.Trim(), StringComparison.Ordinal) && !(string.IsNullOrWhiteSpace(info.Title) && string.IsNullOrEmpty(back.Title))) throw new IOException("Verification failed: title was not saved.");
            if (!removeCover && info.Cover != null && (back.Cover == null || !back.Cover.SequenceEqual(info.Cover))) throw new IOException("Verification failed: cover was not saved.");
            if (!string.IsNullOrWhiteSpace(info.Lyrics) && string.IsNullOrWhiteSpace(back.Lyrics)) throw new IOException("Verification failed: lyrics were not saved.");
            System.IO.File.SetAttributes(path, FileAttributes.Normal);
            System.IO.File.Move(temp, path, true);
            System.IO.File.SetAttributes(path, attrs);
        }
        finally { try { if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp); } catch { } }
    }
    static string? Nz(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
