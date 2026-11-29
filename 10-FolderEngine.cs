using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace FolderIcon;

public static class FolderEngine
{
    public const string DefaultIni = "[.ShellClassInfo]\r\nIconResource=folder.ico,0\r\n[ViewState]\r\nMode=\r\nVid=\r\nFolderType=Generic\r\n";
    static readonly FileAttributes Metadata = FileAttributes.Hidden | FileAttributes.System;
    static readonly string[] IconKeys = ["IconResource", "IconFile", "IconIndex"];

    public static string ValidateFolder(string path)
    {
        path = Path.GetFullPath(path);
        if (!Directory.Exists(path)) throw new DirectoryNotFoundException(path);
        if (Path.GetPathRoot(path)!.TrimEnd('\\','/') == path.TrimEnd('\\','/'))
            throw new IOException("Drive roots cannot be customized.");
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Links and junctions are not supported. Choose the actual folder.");
        foreach (var name in new[] { "desktop.ini", "folder.ico" })
        {
            var file = Path.Combine(path, name);
            if (Directory.Exists(file) || (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0))
                throw new IOException("The metadata path is a directory or link: " + name);
        }
        return path;
    }

    public static string SafeName(string raw)
    {
        string name = (raw ?? "").Trim().TrimEnd('.',' ');
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        if (string.IsNullOrWhiteSpace(name)) name = "Folder";
        if (Regex.IsMatch(name.Split('.')[0], @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$", RegexOptions.IgnoreCase)) name = "_" + name;
        return name;
    }
    // New folder named after the source file.
    public static string Create(string parent, string sourceName, byte[] ico) => CreateCore(parent, SafeName(Path.GetFileNameWithoutExtension(sourceName)), false, ico);
    // New folder with a name the user typed.
    public static string CreateNamed(string parent, string name, byte[] ico) => CreateCore(parent, SafeName(name), false, ico);
    // New folder with no visible name: 1, 2, 3... non-breaking spaces. Taken names are skipped, so any number of them can coexist.
    public static string CreateInvisible(string parent, byte[] ico) => CreateCore(parent, "", true, ico);

    // The default place for a new folder: right beside the icon file it came from.
    public static string Destination(string sourceFile, string? chosen) =>
        !string.IsNullOrWhiteSpace(chosen) ? chosen! : Path.GetDirectoryName(Path.GetFullPath(sourceFile))!;

    static string CreateCore(string parent, string name, bool invisible, byte[] ico)
    {
        if (!Directory.Exists(parent)) throw new DirectoryNotFoundException(parent);
        // Existing folders are never silently reused. Reserve the name atomically on Windows.
        string target = "";
        int max = invisible ? 200 : 10000;
        for (int i = 1; i < max; i++)
        {
            string leaf = invisible ? new string('\u00A0', i) : (i == 1 ? name : $"{name} ({i})");
            string candidate = Path.Combine(parent, leaf);
            if (OperatingSystem.IsWindows())
            {
                if (CreateDirectoryW(candidate, IntPtr.Zero)) { target = candidate; break; }
                int error = Marshal.GetLastWin32Error();
                if (error is 80 or 183) continue;
                throw new System.ComponentModel.Win32Exception(error);
            }
            if (Directory.Exists(candidate) || File.Exists(candidate)) continue;
            Directory.CreateDirectory(candidate); target = candidate; break;
        }
        if (target.Length == 0) throw new IOException("No free folder name found.");
        try { Apply(target, ico); Notify(target, true); return target; }
        catch { try { if (!Directory.EnumerateFileSystemEntries(target).Any()) Directory.Delete(target); } catch { } throw; }
    }

    // A truly empty name is invalid on Windows. NBSP is legal and displays blank.
    public static string HideNewFolderName(string folder)
    {
        folder=ValidateFolder(folder);
        string parent=Path.GetDirectoryName(folder)!;
        if(Path.GetFileName(folder).All(c=>c=='\u00A0'))return folder;
        for(int i=1;i<=100;i++)
        {
            string target=Path.Combine(parent,new string('\u00A0',i));
            if(Directory.Exists(target)||File.Exists(target))continue;
            try { Directory.Move(folder,target);Notify(folder,true);Notify(target,true);return target; }
            catch(IOException) when(Directory.Exists(target)||File.Exists(target)){ }
        }
        throw new IOException("No unused blank folder name is available.");
    }

    // Everything Apply or Reset can change in a folder, so it can be put back exactly.
    public sealed record Backup(string Folder, byte[]? Ico, int IcoAttrs, byte[]? Ini, int IniAttrs, int FolderAttrs);
    public static Backup TakeBackup(string folder)
    {
        folder = Path.GetFullPath(folder);
        var ico = Snapshot.Read(Path.Combine(folder, "folder.ico")); var ini = Snapshot.Read(Path.Combine(folder, "desktop.ini"));
        return new Backup(folder, ico.Bytes, (int)ico.Attrs, ini.Bytes, (int)ini.Attrs, (int)File.GetAttributes(folder));
    }
    public static void RestoreBackup(Backup b)
    {
        if (!Directory.Exists(b.Folder)) throw new DirectoryNotFoundException(b.Folder);
        string icoPath = Path.Combine(b.Folder, "folder.ico"), iniPath = Path.Combine(b.Folder, "desktop.ini");
        new Snapshot(b.Ico, (FileAttributes)b.IcoAttrs).Restore(icoPath); new Snapshot(b.Ini, (FileAttributes)b.IniAttrs).Restore(iniPath);
        File.SetAttributes(b.Folder, (FileAttributes)b.FolderAttrs); Notify(b.Folder, false);
    }
    // The picture of the icon a folder shows now, as ICO bytes, when desktop.ini points at an .ico file. Null when the folder has no such icon.
    public static byte[]? ReadIconFile(string folder)
    {
        string ini = Path.Combine(folder, "desktop.ini"); if (!File.Exists(ini)) return null;
        string section = "";
        foreach (string line in Lines(DecodeIni(File.ReadAllBytes(ini))))
        {
            string t = line.Trim(); if (t.StartsWith('[') && t.EndsWith(']')) { section = t; continue; }
            if (!section.Equals("[.ShellClassInfo]", StringComparison.OrdinalIgnoreCase)) continue;
            int eq = t.IndexOf('='); if (eq < 0) continue; string key = t[..eq].Trim(), value = t[(eq + 1)..].Trim();
            if (!key.Equals("IconResource", StringComparison.OrdinalIgnoreCase) && !key.Equals("IconFile", StringComparison.OrdinalIgnoreCase)) continue;
            int comma = value.LastIndexOf(','); if (comma > 0 && int.TryParse(value[(comma + 1)..].Trim(), out _)) value = value[..comma];
            value = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
            string file = Path.IsPathRooted(value) ? value : Path.Combine(folder, value);
            if (file.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && File.Exists(file)) return File.ReadAllBytes(file);
        }
        return null;
    }
    public static bool HasIconFile(string folder) => File.Exists(Path.Combine(folder, "folder.ico"));

    public static void Apply(string folder, byte[] ico)
    {
        folder = ValidateFolder(folder);
        if (ico.Length < 22 || ico[0] != 0 || ico[1] != 0 || ico[2] != 1 || ico[3] != 0)
            throw new InvalidDataException("Invalid ICO data.");
        string iniPath = Path.Combine(folder, "desktop.ini"), iconPath = Path.Combine(folder, "folder.ico");
        var ini = Snapshot.Read(iniPath); var icon = Snapshot.Read(iconPath);
        var folderAttrs = File.GetAttributes(folder);
        try
        {
            string text = ini.Bytes == null ? DefaultIni : SetIcon(DecodeIni(ini.Bytes));
            Write(iconPath, ico, (icon.Attrs & ~FileAttributes.ReadOnly) | Metadata);
            Write(iniPath, new UnicodeEncoding(false, true).GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray(), (ini.Attrs & ~FileAttributes.ReadOnly) | Metadata);
            File.SetAttributes(folder, folderAttrs | FileAttributes.System);
        }
        catch (Exception failure)
        {
            try { icon.Restore(iconPath); ini.Restore(iniPath); File.SetAttributes(folder, folderAttrs); }
            catch (Exception rollback) { throw new IOException("Operation failed; automatic rollback also failed. Inspect the selected folder. " + rollback.Message, failure); }
            throw;
        }
        Notify(folder, false);
    }

    // Takes the icon off a folder. The icon is not thrown away: the largest picture in folder.ico is saved as a normal
    // PNG inside the folder (folder-icon.png) before folder.ico is deleted. Returns that PNG path, or null when no icon file was ours.
    public static string? Reset(string folder, bool keepImage = true)
    {
        folder = ValidateFolder(folder);
        string iniPath = Path.Combine(folder, "desktop.ini"), iconPath = Path.Combine(folder, "folder.ico");
        var ini = Snapshot.Read(iniPath); var icon = Snapshot.Read(iconPath); var attrs = File.GetAttributes(folder);
        if (ini.Bytes == null) return null; // Never delete an unrelated folder.ico.
        string original = DecodeIni(ini.Bytes);
        bool ownsIcon = ReferencesLocalIcon(original);
        string cleaned = RemoveIconKeys(original);
        // A desktop.ini with no icon lines is not ours to touch (it may hold a localized name, an info tip...).
        static string Flat(string t) => string.Join("\n", Lines(t).Select(l => l.TrimEnd()).Where(l => l.Length > 0));
        if (Flat(cleaned) == Flat(original)) return null;
        string? image = null; bool perm = AppSettings.PermanentDelete || !keepImage; if (perm) keepImage = false;
        try
        {
            if (ownsIcon && keepImage && icon.Bytes != null) image = SaveIconImage(folder, icon.Bytes);
            if (HasOtherSettings(cleaned))
                Write(iniPath, new UnicodeEncoding(false,true).GetPreamble().Concat(Encoding.Unicode.GetBytes(cleaned)).ToArray(), ini.Attrs);
            else
            {
                Delete(iniPath);
                File.SetAttributes(folder, attrs & ~(FileAttributes.ReadOnly | FileAttributes.System));
            }
            if (ownsIcon) { if (perm) Delete(iconPath); else Recycle(iconPath); }
        }
        catch (Exception failure)
        {
            try { icon.Restore(iconPath); ini.Restore(iniPath); File.SetAttributes(folder, attrs); if (image != null) File.Delete(image); }
            catch (Exception rollback) { throw new IOException("Reset failed; automatic rollback also failed. Inspect the selected folder. " + rollback.Message, failure); }
            throw;
        }
        Notify(folder, false);
        return image;
    }

    // Largest frame of an ICO as PNG bytes. Our own icons store PNG frames, so those are copied byte for byte.
    public static byte[] IconToPng(byte[] ico)
    {
        byte[] png;
        try
        {
            int count = BitConverter.ToUInt16(ico, 4), best = -1; long bestArea = -1;
            for (int i = 0; i < count; i++)
            {
                int o = 6 + i * 16; int w = ico[o] == 0 ? 256 : ico[o], h = ico[o + 1] == 0 ? 256 : ico[o + 1];
                if (BitConverter.ToUInt32(ico, o + 8) > 0 && (long)w * h > bestArea) { bestArea = (long)w * h; best = i; }
            }
            if (best < 0) throw new InvalidDataException();
            int e = 6 + best * 16, len = (int)BitConverter.ToUInt32(ico, e + 8), off = (int)BitConverter.ToUInt32(ico, e + 12);
            if (len > 8 && ico[off] == 0x89 && ico[off + 1] == 0x50 && ico[off + 2] == 0x4E && ico[off + 3] == 0x47) png = ico[off..(off + len)];
            else
            {
                int w = ico[e] == 0 ? 256 : ico[e], h = ico[e + 1] == 0 ? 256 : ico[e + 1];
                using var ms = new MemoryStream(ico); using var icon = new System.Drawing.Icon(ms, w, h); using var bmp = icon.ToBitmap();
                using var outMs = new MemoryStream(); bmp.Save(outMs, System.Drawing.Imaging.ImageFormat.Png); png = outMs.ToArray();
            }
        }
        catch (Exception ex) when (ex is not IOException || ex is InvalidDataException)
        {
            throw new IOException("The icon could not be read as a picture, so nothing was changed.", ex);
        }
        return png;
    }

    static string SaveIconImage(string folder, byte[] ico)
    {
        byte[] png = IconToPng(ico);
        for (int n = 1; n < 1000; n++)
        {
            string path = Path.Combine(folder, n == 1 ? "folder-icon.png" : $"folder-icon ({n}).png");
            if (File.Exists(path) || Directory.Exists(path)) continue;
            try { using var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write); fs.Write(png); return path; }
            catch (IOException) when (File.Exists(path)) { }
        }
        throw new IOException("No free name for the picture was found.");
    }

    static void Write(string path, byte[] bytes, FileAttributes attrs)
    {
        if (File.Exists(path)) File.SetAttributes(path, File.GetAttributes(path) & ~(FileAttributes.ReadOnly | Metadata));
        // No fixed temporary name, and no writes to other user files.
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temp, bytes); File.Move(temp, path, true); File.SetAttributes(path, attrs == 0 ? FileAttributes.Normal : attrs); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    // Sends one file to the Recycle Bin (Windows only). Falls back to a normal delete if the bin is not available.
    static void Recycle(string path)
    {
        if (!File.Exists(path)) return;
        File.SetAttributes(path, FileAttributes.Normal);
        if (OperatingSystem.IsWindows())
        {
            var op = new ShFileOp { wFunc = 3, pFrom = path + "\0\0", fFlags = 0x0040 | 0x0010 | 0x0400 | 0x0004 };
            if (SHFileOperationW(ref op) == 0 && !op.fAnyOperationsAborted && !File.Exists(path)) return;
        }
        File.Delete(path);
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 8)]
    struct ShFileOp { public IntPtr hwnd; public uint wFunc; [MarshalAs(UnmanagedType.LPWStr)] public string pFrom; [MarshalAs(UnmanagedType.LPWStr)] public string? pTo; public ushort fFlags; [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted; public IntPtr hNameMappings; [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref ShFileOp op);
    static void Delete(string path) { if (!File.Exists(path)) return; File.SetAttributes(path, FileAttributes.Normal); File.Delete(path); }
    sealed record Snapshot(byte[]? Bytes, FileAttributes Attrs)
    {
        public static Snapshot Read(string path) => File.Exists(path) ? new(File.ReadAllBytes(path),File.GetAttributes(path)) : new(null,0);
        public void Restore(string path) { if (Bytes == null) Delete(path); else Write(path, Bytes, Attrs); }
    }

    public static string DecodeIni(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 255 && bytes[1] == 254) return Encoding.Unicode.GetString(bytes,2,bytes.Length-2);
        if (bytes.Length >= 2 && bytes[0] == 254 && bytes[1] == 255) return Encoding.BigEndianUnicode.GetString(bytes,2,bytes.Length-2);
        if (bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191) return Encoding.UTF8.GetString(bytes,3,bytes.Length-3);
        try { return new UTF8Encoding(false,true).GetString(bytes); }
        catch (DecoderFallbackException) { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); return Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.ANSICodePage).GetString(bytes); }
    }
    static string[] Lines(string text) => text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
    public static string RemoveIconKeys(string text)
    {
        string section = ""; var lines = new List<string>();
        foreach (string line in Lines(text))
        {
            string trim = line.Trim();
            if (trim.StartsWith('[') && trim.EndsWith(']')) section = trim;
            if (section.Equals("[.ShellClassInfo]",StringComparison.OrdinalIgnoreCase) && IconKeys.Any(k => Regex.IsMatch(trim, "^"+k+@"\s*=",RegexOptions.IgnoreCase))) continue;
            lines.Add(line);
        }
        return string.Join("\r\n",lines).TrimEnd('\r','\n')+"\r\n";
    }
    public static string SetIcon(string text)
    {
        string cleaned = RemoveIconKeys(text);
        var lines = Lines(cleaned).ToList();
        int index = lines.FindIndex(s => s.Trim().Equals("[.ShellClassInfo]",StringComparison.OrdinalIgnoreCase));
        if (index < 0) { lines.Insert(0,"[.ShellClassInfo]"); index = 0; }
        lines.Insert(index+1,"IconResource=folder.ico,0");
        return string.Join("\r\n",lines).TrimEnd('\r','\n')+"\r\n";
    }
    public static bool ReferencesLocalIcon(string text)
    {
        string section = "";
        foreach (string line in Lines(text))
        {
            string t = line.Trim(); if (t.StartsWith('[') && t.EndsWith(']')) section = t;
            if (!section.Equals("[.ShellClassInfo]",StringComparison.OrdinalIgnoreCase)) continue;
            int eq=t.IndexOf('='); if(eq<0) continue;
            string key=t[..eq].Trim(), value=t[(eq+1)..].Trim().Trim('"');
            if (key.Equals("IconResource",StringComparison.OrdinalIgnoreCase)) value=value.Split(',')[0].Trim().Trim('"');
            if ((key.Equals("IconResource",StringComparison.OrdinalIgnoreCase)||key.Equals("IconFile",StringComparison.OrdinalIgnoreCase)) && (value.Equals("folder.ico",StringComparison.OrdinalIgnoreCase)||value.Equals(@".\folder.ico",StringComparison.OrdinalIgnoreCase))) return true;
        }
        return false;
    }
    public static bool HasOtherSettings(string text)
    {
        string section="";
        foreach(string line in Lines(text))
        {
            string t=line.Trim(); if(t.Length==0||t.StartsWith(';')||t.StartsWith('#'))continue;
            if(t.StartsWith('[')&&t.EndsWith(']')) {section=t; continue;}
            if(section.Equals("[ViewState]",StringComparison.OrdinalIgnoreCase) && (t.Equals("Mode=",StringComparison.OrdinalIgnoreCase)||t.Equals("Vid=",StringComparison.OrdinalIgnoreCase)||t.Equals("FolderType=Generic",StringComparison.OrdinalIgnoreCase)))continue;
            return true;
        }
        return false;
    }

    public static void Notify(string path, bool created)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            // PIDLs also handle Unicode paths that exceed SHCNF_PATH's MAX_PATH limit.
            NotifyOne(path, created ? 0x00000008 : 0x00002000);
            NotifyOne(path, 0x00000800); NotifyOne(path,0x00001000);
            string? parent = Path.GetDirectoryName(path); if(parent != null) NotifyOne(parent,0x00001000);
        }
        catch { /* A Shell notification failure must never undo a successful filesystem operation. */ }
    }
    static void NotifyOne(string path,int evt)
    {
        IntPtr pidl=IntPtr.Zero;
        try
        {
            if(SHParseDisplayName(path,IntPtr.Zero,out pidl,0,out _) == 0 && pidl!=IntPtr.Zero) SHChangeNotify(evt,0x2000,pidl,IntPtr.Zero);
        }
        finally {if(pidl!=IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool CreateDirectoryW(string path,IntPtr security);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHParseDisplayName(string name,IntPtr bind,out IntPtr pidl,uint flags,out uint attrs);
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int evt,uint flags,IntPtr item1,IntPtr item2);
}
