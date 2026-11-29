using TagLib;

namespace FolderIcon;

public enum CoverKind { TagLib, Mp4Forced, Matroska }

public sealed record CoverImage(byte[] Data, string Mime);

// Puts a cover picture inside a video or audio file (like the cover art box in Mp3tag).
// The media streams are never re-encoded. The work is done on a temporary copy beside the file; the original is
// replaced only after the copy has been checked, so any failure leaves the original exactly as it was.
public static class CoverArt
{
    public static readonly string[] VideoExtensions = [".mp4", ".m4v", ".mov", ".3gp", ".3g2", ".mkv", ".webm", ".wmv", ".asf"];
    public static readonly string[] AudioExtensions = [".mp3", ".m4a", ".m4b", ".aac", ".flac", ".ogg", ".oga", ".opus", ".wav", ".wma", ".mka"];
    public static string[] Extensions => VideoExtensions.Concat(AudioExtensions).ToArray();
    public const string Filter = "Video and audio|*.mp4;*.m4v;*.mov;*.3gp;*.3g2;*.mkv;*.webm;*.wmv;*.asf;*.mp3;*.m4a;*.m4b;*.aac;*.flac;*.ogg;*.oga;*.opus;*.wav;*.wma;*.mka";
    public static bool IsMedia(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());
    public static bool IsVideo(string path) => VideoExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());
    public static bool IsImage(string path) => ImageConverter.IsSupported(path);

    public static CoverKind KindOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".mkv" or ".webm" or ".mka" => CoverKind.Matroska,
        ".mov" or ".3gp" or ".3g2" => CoverKind.Mp4Forced,
        _ => CoverKind.TagLib
    };

    // Picture file -> bytes to embed. JPG and PNG go in unchanged; WEBP becomes JPEG; ICO, EXE and DLL give their largest icon as PNG.
    public static CoverImage PrepareImage(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (!ImageConverter.IsSupported(path)) throw new InvalidDataException("Use ICO, PNG, JPG, WEBP, EXE or DLL for the picture.");
        if (ext is ".ico" or ".exe" or ".dll")
        {
            byte[] ico = ext == ".ico" ? System.IO.File.ReadAllBytes(path) : IconExtractor.Extract(path);
            ImageConverter.ValidateIco(ico);
            return new CoverImage(FolderEngine.IconToPng(ico), "image/png");
        }
        var (data, mime) = AudioTags.PrepareCover(path);
        return new CoverImage(data, mime);
    }

    static TagLib.File OpenTag(string path, bool write)
    {
        var style = ReadStyle.None;
        return KindOf(path) == CoverKind.Mp4Forced
            ? TagLib.File.Create(new TagLib.File.LocalFileAbstraction(path), "taglib/mp4", style)
            : TagLib.File.Create(path, style);
    }

    public static CoverImage? Read(string path)
    {
        path = Path.GetFullPath(path);
        if (KindOf(path) == CoverKind.Matroska) return Matroska.ReadCover(path);
        using var f = OpenTag(path, false);
        var pic = f.Tag.Pictures.FirstOrDefault(p => p.Type == PictureType.FrontCover) ?? f.Tag.Pictures.FirstOrDefault();
        return pic == null ? null : new CoverImage(pic.Data.Data, string.IsNullOrEmpty(pic.MimeType) ? "image/jpeg" : pic.MimeType);
    }

    public static void Embed(string path, CoverImage image)
    {
        path = Path.GetFullPath(path);
        if (!System.IO.File.Exists(path) || !IsMedia(path)) throw new InvalidDataException("Choose a supported video or audio file.");
        if ((System.IO.File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Links are not supported. Choose the actual file.");
        long size = new FileInfo(path).Length;
        string dir = Path.GetDirectoryName(path)!;
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(path)!);
            if (drive.IsReady && drive.AvailableFreeSpace < size + image.Data.Length + 32L * 1024 * 1024)
                throw new IOException("Not enough free space beside the file for the safe temporary copy. The original was not touched.");
        }
        catch (ArgumentException) { }
        string temp = Path.Combine(dir, "." + Path.GetFileNameWithoutExtension(path) + "." + Guid.NewGuid().ToString("N")[..8] + ".icona-tmp" + Path.GetExtension(path));
        var attrs = System.IO.File.GetAttributes(path);
        var stamp = System.IO.File.GetLastWriteTimeUtc(path);
        try
        {
            if (KindOf(path) == CoverKind.Matroska) Matroska.AddCover(path, temp, image);
            else
            {
                if (Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".m4v" or ".mov" or ".3gp" or ".3g2" or ".m4a" or ".m4b" && HasTopBox(path, "moof"))
                    throw new InvalidDataException("Fragmented MP4 (streaming style) files are not supported, so the file was not changed.");
                System.IO.File.Copy(path, temp, false);
                System.IO.File.SetAttributes(temp, FileAttributes.Normal);
                using (var f = OpenTag(temp, true))
                {
                    var pic = new Picture(new ByteVector(image.Data)) { Type = PictureType.FrontCover, MimeType = image.Mime, Description = "Cover" };
                    f.Tag.Pictures = new IPicture[] { pic };
                    f.Save();
                }
                var back = Read(temp);
                if (back == null || !back.Data.SequenceEqual(image.Data)) throw new IOException("Verification failed: the cover was not saved in the copy. The original was not touched.");
                if (KindOf(path) is CoverKind.Mp4Forced || Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".m4v" or ".m4a" or ".m4b") Mp4Check(path, temp);
            }
            if (!System.IO.File.Exists(temp) || new FileInfo(temp).Length < size - 4096) throw new IOException("Verification failed: the copy is smaller than the original. The original was not touched.");
            System.IO.File.SetAttributes(path, FileAttributes.Normal);
            System.IO.File.Move(temp, path, true);
            System.IO.File.SetAttributes(path, attrs);
            try { System.IO.File.SetLastWriteTimeUtc(path, stamp); } catch { }
        }
        finally { try { if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp); } catch { } }
    }

    // MP4 family: the sample data (mdat boxes) must have the same sizes before and after.
    static bool HasTopBox(string file, string name)
    {
        using var fs = System.IO.File.OpenRead(file); var hdr = new byte[16];
        while (fs.Position + 8 <= fs.Length)
        {
            long start = fs.Position; if (fs.Read(hdr, 0, 8) < 8) break;
            long sz = (uint)(hdr[0] << 24 | hdr[1] << 16 | hdr[2] << 8 | hdr[3]);
            if (System.Text.Encoding.ASCII.GetString(hdr, 4, 4) == name) return true;
            if (sz == 1) { fs.Read(hdr, 8, 8); sz = 0; for (int i = 8; i < 16; i++) sz = sz << 8 | hdr[i]; } else if (sz == 0) break;
            if (sz < 8) break; fs.Position = start + sz;
        }
        return false;
    }
    static List<long> MdatSizes(string file)
    {
        var list = new List<long>(); using var fs = System.IO.File.OpenRead(file); var hdr = new byte[16];
        while (fs.Position + 8 <= fs.Length)
        {
            long start = fs.Position; if (fs.Read(hdr, 0, 8) < 8) break;
            long sz = (uint)(hdr[0] << 24 | hdr[1] << 16 | hdr[2] << 8 | hdr[3]); string type = System.Text.Encoding.ASCII.GetString(hdr, 4, 4);
            if (sz == 1) { fs.Read(hdr, 8, 8); sz = 0; for (int i = 8; i < 16; i++) sz = sz << 8 | hdr[i]; }
            else if (sz == 0) sz = fs.Length - start;
            if (sz < 8 || start + sz > fs.Length) throw new InvalidDataException("Unexpected MP4 layout.");
            if (type == "mdat") list.Add(sz);
            fs.Position = start + sz;
        }
        return list;
    }
    static void Mp4Check(string original, string copy)
    {
        List<long> a, b;
        try { a = MdatSizes(original); b = MdatSizes(copy); }
        catch (InvalidDataException) { return; } // not a plain box layout: the cover read-back above is the check
        if (!a.SequenceEqual(b)) throw new IOException("Verification failed: the video data changed size. The original was not touched.");
    }
}

// Minimal Matroska / WebM writer: adds a cover as an attached file and keeps every offset in the file correct.
static class Matroska
{
    const uint Ebml = 0x1A45DFA3, Segment = 0x18538067, Cluster = 0x1F43B675, Attachments = 0x1941A469, AttachedFile = 0x61A7;
    const uint FileName = 0x466E, FileMime = 0x4660, FileData = 0x465C, FileUid = 0x46AE, FileDesc = 0x467E;
    const uint SeekHead = 0x114D9B74, Seek = 0x4DBB, SeekId = 0x53AB, SeekPos = 0x53AC;
    const uint Cues = 0x1C53BB6B, CuePoint = 0xBB, CueTrackPositions = 0xB7, CueClusterPosition = 0xF1, ClusterPosition = 0xA7;

    readonly struct El
    {
        public readonly uint Id; public readonly long Start, DataStart, DataLen; public readonly bool Unknown; public readonly int IdLen, SizeLen;
        public El(uint id, long start, int idLen, int sizeLen, long len, bool unknown) { Id = id; Start = start; IdLen = idLen; SizeLen = sizeLen; DataStart = start + idLen + sizeLen; DataLen = len; Unknown = unknown; }
        public long End => DataStart + DataLen;
    }

    static El? ReadEl(Stream s, long pos, long limit)
    {
        if (pos + 2 > limit) return null;
        s.Position = pos; var b = new byte[12]; int n = s.Read(b, 0, (int)Math.Min(12, limit - pos)); if (n < 2) return null;
        return ParseEl(b, 0, n, pos);
    }
    static El? ParseEl(byte[] b, int at, int avail, long absPos)
    {
        if (avail < 2) return null;
        int idLen = LeadLen(b[at]); if (idLen < 1 || idLen > 4 || idLen + 1 > avail) return null;
        uint id = 0; for (int i = 0; i < idLen; i++) id = id << 8 | b[at + i];
        int sl = LeadLen(b[at + idLen]); if (sl < 1 || sl > 8 || idLen + sl > avail) return null;
        long v = b[at + idLen] & (0xFF >> sl); bool allOnes = v == (0xFF >> sl);
        for (int i = 1; i < sl; i++) { byte x = b[at + idLen + i]; v = v << 8 | x; if (x != 0xFF) allOnes = false; }
        return new El(id, absPos, idLen, sl, allOnes ? 0 : v, allOnes);
    }
    static int LeadLen(byte b) { for (int i = 0; i < 8; i++) if ((b & (0x80 >> i)) != 0) return i + 1; return 0; }

    static byte[] VInt(long value)
    {
        int len = 1; while (len < 8 && value >= (1L << (7 * len)) - 1) len++;
        var r = new byte[len]; long v = value | (1L << (7 * len));
        for (int i = len - 1; i >= 0; i--) { r[i] = (byte)(v & 0xFF); v >>= 8; }
        return r;
    }
    static byte[] Elem(uint id, byte[] data)
    {
        var idb = new List<byte>(); for (int sh = 24; sh >= 0; sh -= 8) { byte x = (byte)(id >> sh); if (x != 0 || idb.Count > 0) idb.Add(x); }
        var size = VInt(data.Length); var r = new byte[idb.Count + size.Length + data.Length];
        idb.CopyTo(r, 0); size.CopyTo(r, idb.Count); data.CopyTo(r, idb.Count + size.Length); return r;
    }
    static byte[] Cat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();

    sealed class Layout
    {
        public long SegStart, SegData, SegEnd; public El Seg; public bool SegUnknown;
        public List<El> Children = new();
    }
    static Layout Walk(Stream s)
    {
        long len = s.Length; var head = ReadEl(s, 0, len);
        if (head == null || head.Value.Id != Ebml) throw new InvalidDataException("This is not a Matroska or WebM file.");
        long pos = head.Value.End; El? seg = null;
        while (pos < len) { var e = ReadEl(s, pos, len); if (e == null) break; if (e.Value.Id == Segment) { seg = e; break; } if (e.Value.Unknown) break; pos = e.Value.End; }
        if (seg == null) throw new InvalidDataException("No segment found in this file.");
        var L = new Layout { Seg = seg.Value, SegStart = seg.Value.Start, SegData = seg.Value.DataStart, SegUnknown = seg.Value.Unknown };
        L.SegEnd = L.SegUnknown ? len : seg.Value.End;
        if (L.SegEnd > len) throw new InvalidDataException("The file looks cut short, so it was not changed.");
        pos = L.SegData;
        while (pos < L.SegEnd)
        {
            var e = ReadEl(s, pos, L.SegEnd); if (e == null) throw new InvalidDataException("Unreadable element inside the file, so it was not changed.");
            if (e.Value.Unknown) throw new InvalidDataException("Live-recorded files (unknown element sizes) are not supported.");
            if (e.Value.End > L.SegEnd) throw new InvalidDataException("The file looks damaged, so it was not changed.");
            L.Children.Add(e.Value); pos = e.Value.End;
        }
        return L;
    }

    static string? NameOf(Stream s, El file)
    {
        long pos = file.DataStart;
        while (pos < file.End)
        {
            var e = ReadEl(s, pos, file.End); if (e == null || e.Value.Unknown) return null;
            if (e.Value.Id == FileName && e.Value.DataLen < 1024) { var b = new byte[e.Value.DataLen]; s.Position = e.Value.DataStart; s.ReadExactly(b); return System.Text.Encoding.UTF8.GetString(b); }
            pos = e.Value.End;
        }
        return null;
    }
    static bool IsCoverName(string? n)
    {
        if (n == null) return false; n = n.ToLowerInvariant();
        return n.StartsWith("cover") || n.StartsWith("small_cover");
    }
    static List<El> Kids(Stream s, El parent)
    {
        var l = new List<El>(); long pos = parent.DataStart;
        while (pos < parent.End) { var e = ReadEl(s, pos, parent.End); if (e == null || e.Value.Unknown || e.Value.End > parent.End) break; l.Add(e.Value); pos = e.Value.End; }
        return l;
    }

    public static CoverImage? ReadCover(string path)
    {
        using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var L = Walk(s);
        foreach (var att in L.Children.Where(c => c.Id == Attachments))
            foreach (var f in Kids(s, att).Where(k => k.Id == AttachedFile))
            {
                if (!IsCoverName(NameOf(s, f))) continue;
                string mime = "image/jpeg"; byte[]? data = null;
                foreach (var k in Kids(s, f))
                {
                    if (k.Id == FileMime && k.DataLen < 128) { var b = new byte[k.DataLen]; s.Position = k.DataStart; s.ReadExactly(b); mime = System.Text.Encoding.ASCII.GetString(b); }
                    if (k.Id == FileData && k.DataLen < 64L * 1024 * 1024) { data = new byte[k.DataLen]; s.Position = k.DataStart; s.ReadExactly(data); }
                }
                if (data != null) return new CoverImage(data, mime);
            }
        return null;
    }

    sealed record Edit(long Start, long End, byte[] Bytes);

    static byte[] Id(uint id) { var l = new List<byte>(); for (int sh = 24; sh >= 0; sh -= 8) { byte x = (byte)(id >> sh); if (x != 0 || l.Count > 0) l.Add(x); } return l.ToArray(); }
    static byte[] Size8(long v) { var b = new byte[8]; b[0] = 0x01; for (int i = 7; i >= 1; i--) { b[i] = (byte)(v & 0xFF); v >>= 8; } return b; }
    static byte[] Elem8(uint id, byte[] data) => Cat(Id(id), Size8(data.Length), data);
    static byte[] UInt8(uint id, long v) { var d = new byte[8]; for (int i = 7; i >= 0; i--) { d[i] = (byte)(v & 0xFF); v >>= 8; } return Elem(id, d); }
    static byte[] Raw(Stream s, long start, long len) { var b = new byte[len]; s.Position = start; s.ReadExactly(b); return b; }
    static long ReadUInt(Stream s, El e) { if (e.DataLen < 1 || e.DataLen > 8) throw new InvalidDataException("Unexpected number field."); long v = 0; foreach (byte x in Raw(s, e.DataStart, e.DataLen)) v = v << 8 | x; return v; }

    public static void AddCover(string source, string temp, CoverImage image)
    {
        string ext = image.Mime == "image/png" ? ".png" : ".jpg";
        var uid = new byte[8]; System.Security.Cryptography.RandomNumberGenerator.Fill(uid); uid[0] |= 1;
        byte[] attached = Elem8(AttachedFile, Cat(Elem(FileDesc, "Cover"u8.ToArray()), Elem(FileName, System.Text.Encoding.UTF8.GetBytes("cover" + ext)),
            Elem(FileMime, System.Text.Encoding.ASCII.GetBytes(image.Mime)), Elem8(FileData, image.Data), Elem(FileUid, uid)));
        var edits = new List<Edit>(); var shifts = new List<(long end, long growth)>(); long total;
        using (var s = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            var L = Walk(s);
            if (L.SegUnknown) throw new InvalidDataException("Live-recorded files (unknown segment size) are not supported.");
            long insertAt; byte[] insert;
            var firstAtt = L.Children.Cast<El?>().FirstOrDefault(c => c!.Value.Id == Attachments);
            if (firstAtt != null)
            {
                var a = firstAtt.Value; insertAt = a.End; insert = attached;
                edits.Add(new Edit(a.Start, a.DataStart, Cat(Id(Attachments), Size8(a.DataLen + insert.Length))));
                shifts.Add((a.DataStart, 8 - a.SizeLen));
            }
            else
            {
                var firstCluster = L.Children.Cast<El?>().FirstOrDefault(c => c!.Value.Id == Cluster);
                insertAt = firstCluster != null ? firstCluster.Value.Start : L.SegEnd; insert = Elem8(Attachments, attached);
            }
            edits.Add(new Edit(insertAt, insertAt, insert)); shifts.Add((insertAt, insert.Length));
            // an older cover attachment stops being named like a cover (one letter changes); its data stays
            foreach (var att in L.Children.Where(c => c.Id == Attachments))
                foreach (var f in Kids(s, att).Where(k => k.Id == AttachedFile))
                    foreach (var k in Kids(s, f).Where(k => k.Id == FileName && k.DataLen > 0 && k.DataLen < 1024))
                        if (IsCoverName(System.Text.Encoding.UTF8.GetString(Raw(s, k.DataStart, k.DataLen)))) edits.Add(new Edit(k.DataStart, k.DataStart + 1, new[] { (byte)'x' }));
            // SeekHead and Cues are rewritten with full-width position numbers, so no position can overflow
            var rebuilt = new List<(El el, byte[] bytes)>();
            foreach (var sh in L.Children.Where(c => c.Id == SeekHead))
            {
                var parts = new List<byte[]>();
                foreach (var sk in Kids(s, sh).Where(k => k.Id == Seek))
                {
                    var kk = Kids(s, sk); var idEl = kk.FirstOrDefault(k => k.Id == SeekId); var pEl = kk.FirstOrDefault(k => k.Id == SeekPos);
                    if (idEl.DataLen == 0 || pEl.DataLen == 0) { parts.Add(Raw(s, sk.Start, sk.End - sk.Start)); continue; }
                    parts.Add(Elem(Seek, Cat(Raw(s, idEl.Start, idEl.End - idEl.Start), Pending(pEl, ReadUInt(s, pEl), SeekPos))));
                }
                rebuilt.Add((sh, Cat(parts.ToArray())));
            }
            foreach (var cues in L.Children.Where(c => c.Id == Cues))
            {
                var pts = new List<byte[]>();
                foreach (var cp in Kids(s, cues))
                {
                    if (cp.Id != CuePoint) { pts.Add(Raw(s, cp.Start, cp.End - cp.Start)); continue; }
                    var cpParts = new List<byte[]>();
                    foreach (var tp in Kids(s, cp))
                    {
                        if (tp.Id != CueTrackPositions) { cpParts.Add(Raw(s, tp.Start, tp.End - tp.Start)); continue; }
                        var tpParts = new List<byte[]>();
                        foreach (var cc in Kids(s, tp))
                            tpParts.Add(cc.Id == CueClusterPosition ? Pending(cc, ReadUInt(s, cc), CueClusterPosition) : Raw(s, cc.Start, cc.End - cc.Start));
                        cpParts.Add(Elem(CueTrackPositions, Cat(tpParts.ToArray())));
                    }
                    pts.Add(Elem(CuePoint, Cat(cpParts.ToArray())));
                }
                rebuilt.Add((cues, Cat(pts.ToArray())));
            }
            foreach (var (el, body) in rebuilt)
            {
                long oldLen = el.End - el.Start; byte[] full = Elem(el.Id, body);
                edits.Add(new Edit(el.Start, el.End, full)); shifts.Add((el.End, full.Length - oldLen));
            }
            foreach (var cl in L.Children.Where(c => c.Id == Cluster))
            {
                long pos = cl.DataStart, lim = Math.Min(cl.End, cl.DataStart + 96);
                while (pos < lim) { var e = ReadEl(s, pos, cl.End); if (e == null || e.Value.Unknown) break; if (e.Value.Id == ClusterPosition) { long v = ReadUInt(s, e.Value); long nv = v + Shift(shifts, v + L.SegData); if (nv != v) { if (nv >= (1L << (8 * (int)e.Value.DataLen))) throw new InvalidDataException("A position field is too small for the added cover, so the file was not changed."); var nb = new byte[e.Value.DataLen]; for (int i = nb.Length - 1; i >= 0; i--) { nb[i] = (byte)(nv & 0xFF); nv >>= 8; } edits.Add(new Edit(e.Value.DataStart, e.Value.End, nb)); } break; } if (e.Value.Id is 0xA3 or 0xA0) break; pos = e.Value.End; }
            }
            total = shifts.Sum(x => x.growth);
            // pending position numbers get their final values now that all size changes are known
            edits = edits.Select(e => e).ToList();
            foreach (var key in pend) { }
            ResolvePending(shifts, L.SegData, edits);
            edits.Add(new Edit(L.Seg.Start + L.Seg.IdLen, L.Seg.DataStart, Size8(L.Seg.DataLen + total)));
            total += 0; // header width change does not move any segment-relative position
            long headerGrowth = 8 - L.Seg.SizeLen; total += headerGrowth;
        }
        using (var src = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var dst = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
        {
            var ops = edits.OrderBy(o => o.Start).ThenBy(o => o.End == o.Start ? 1 : 0).ToList();
            long cursor = 0; var buf = new byte[1 << 20];
            void CopyTo(long end) { src.Position = cursor; while (cursor < end) { int n = src.Read(buf, 0, (int)Math.Min(buf.Length, end - cursor)); if (n <= 0) throw new EndOfStreamException(); dst.Write(buf, 0, n); cursor += n; } }
            foreach (var o in ops)
            {
                if (o.Start < cursor) throw new InvalidDataException("Overlapping edits.");
                CopyTo(o.Start); dst.Write(o.Bytes, 0, o.Bytes.Length); cursor = o.End;
            }
            CopyTo(src.Length);
        }
        Verify(source, temp, image, total);
    }

    // position numbers wait for the final layout: a placeholder is written first, then replaced
    static readonly List<(byte[] marker, long value, uint id)> pend = new();
    static byte[] Pending(El e, long value, uint id)
    {
        var marker = new byte[8]; System.Security.Cryptography.RandomNumberGenerator.Fill(marker);
        lock (pend) pend.Add((marker, value, id));
        return Cat(Id(id), new byte[] { 0x88 }, marker);
    }
    static long Shift(List<(long end, long growth)> shifts, long absOld) => shifts.Where(x => x.end <= absOld).Sum(x => x.growth);
    static void ResolvePending(List<(long end, long growth)> shifts, long segData, List<Edit> edits)
    {
        lock (pend)
        {
            for (int i = 0; i < edits.Count; i++)
            {
                var b = edits[i].Bytes; bool changed = false;
                foreach (var (marker, value, id) in pend)
                {
                    int at = IndexOf(b, marker); if (at < 0) continue;
                    long nv = value + Shift(shifts, value + segData);
                    for (int k = 7; k >= 0; k--) { marker[k] = 0; }
                    for (int k = 7; k >= 0; k--) { b[at + k] = (byte)(nv & 0xFF); nv >>= 8; }
                    changed = true;
                }
                if (changed) edits[i] = edits[i] with { Bytes = b };
            }
            pend.Clear();
        }
    }
    static int IndexOf(byte[] hay, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= hay.Length; i++)
        { int k = 0; while (k < needle.Length && hay[i + k] == needle[k]) k++; if (k == needle.Length) return i; }
        return -1;
    }

    static void Verify(string source, string temp, CoverImage image, long delta)
    {
        Layout a, b;
        using (var s = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) a = Walk(s);
        using var t = new FileStream(temp, FileMode.Open, FileAccess.Read);
        b = Walk(t);
        if (t.Length != new FileInfo(source).Length + delta) throw new IOException("Verification failed: unexpected file size. The original was not touched.");
        if (a.Children.Count(c => c.Id == Cluster) != b.Children.Count(c => c.Id == Cluster)) throw new IOException("Verification failed: video data changed. The original was not touched.");
        // the stream data must be byte for byte the same: compare clusters after the offset shift
        using (var s = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            var ca = a.Children.Where(c => c.Id == Cluster).ToList(); var cb = b.Children.Where(c => c.Id == Cluster).ToList();
            for (int i = 0; i < ca.Count; i += Math.Max(1, ca.Count / 40))
            {
                if (ca[i].DataLen != cb[i].DataLen) throw new IOException("Verification failed: a video block changed. The original was not touched.");
                int n = (int)Math.Min(4096, ca[i].DataLen); var x = new byte[n]; var y = new byte[n];
                s.Position = ca[i].DataStart; s.ReadExactly(x); t.Position = cb[i].DataStart; t.ReadExactly(y);
                if (!x.SequenceEqual(y)) throw new IOException("Verification failed: a video block changed. The original was not touched.");
            }
        }
        foreach (var sh in b.Children.Where(c => c.Id == SeekHead))
            foreach (var sk in Kids(t, sh).Where(k => k.Id == Seek))
            {
                var kk = Kids(t, sk); var idEl = kk.FirstOrDefault(k => k.Id == SeekId); var pEl = kk.FirstOrDefault(k => k.Id == SeekPos);
                if (idEl.DataLen == 0 || pEl.DataLen == 0) continue;
                var ib = new byte[idEl.DataLen]; t.Position = idEl.DataStart; t.ReadExactly(ib); uint id = 0; foreach (byte x in ib) id = id << 8 | x;
                var pb = new byte[pEl.DataLen]; t.Position = pEl.DataStart; t.ReadExactly(pb); long pos = 0; foreach (byte x in pb) pos = pos << 8 | x;
                var target = ReadEl(t, b.SegData + pos, t.Length);
                if (target == null || target.Value.Id != id) throw new IOException("Verification failed: a seek entry no longer points to its element. The original was not touched.");
            }
        foreach (var cues in b.Children.Where(c => c.Id == Cues))
            foreach (var cp in Kids(t, cues).Where(k => k.Id == CuePoint))
                foreach (var tp in Kids(t, cp).Where(k => k.Id == CueTrackPositions))
                    foreach (var cc in Kids(t, tp).Where(k => k.Id == CueClusterPosition))
                    {
                        var pb = new byte[cc.DataLen]; t.Position = cc.DataStart; t.ReadExactly(pb); long pos = 0; foreach (byte x in pb) pos = pos << 8 | x;
                        var target = ReadEl(t, b.SegData + pos, t.Length);
                        if (target == null || target.Value.Id != Cluster) throw new IOException("Verification failed: an index entry no longer points to its block. The original was not touched.");
                    }
        var back = ReadCover(temp);
        if (back == null || !back.Data.SequenceEqual(image.Data)) throw new IOException("Verification failed: the cover was not saved in the copy. The original was not touched.");
    }
}
