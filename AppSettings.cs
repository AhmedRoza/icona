namespace FolderIcon;

// Tiny key=value settings file. Kept next to the exe when that folder is writable (portable),
// otherwise in the user's LocalAppData. Older language/theme files are still read.
public static class AppSettings
{
    public static string? Lang, Theme, Font;
    public static bool Invisible = true;
    public static ImageFit Fit = ImageFit.Stretch;
    static string? path;
    static string LegacyDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FolderIcon");

    public static string FilePath(string? exeDir = null)
    {
        bool cache = exeDir == null;
        if (path != null && cache) return path;
        exeDir ??= Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
        string beside = Path.Combine(exeDir, "icona.ini");
        string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "icona", "icona.ini");
        string chosen;
        if (File.Exists(beside)) chosen = beside;
        else if (File.Exists(fallback)) chosen = fallback;
        else chosen = CanWrite(exeDir) ? beside : fallback;
        if (cache) path = chosen;
        return chosen;
    }
    static bool CanWrite(string dir)
    {
        try
        {
            string probe = Path.Combine(dir, ".icona-" + Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllBytes(probe, [0]); File.Delete(probe); return true;
        }
        catch { return false; }
    }

    public static void Load(string? file = null)
    {
        Lang = null; Theme = null; Font = null; Invisible = true; Fit = ImageFit.Stretch;
        file ??= FilePath();
        try
        {
            if (File.Exists(file))
            {
                foreach (string raw in File.ReadAllLines(file))
                {
                    int eq = raw.IndexOf('='); if (eq < 1) continue;
                    string k = raw[..eq].Trim().ToLowerInvariant(), v = raw[(eq + 1)..].Trim();
                    if (k == "lang" && v is "ar" or "en") Lang = v;
                    else if (k == "theme" && v is "light" or "dark") Theme = v;
                    else if (k == "invisible") Invisible = v != "0";
                    else if (k == "fit" && Enum.TryParse<ImageFit>(v, true, out var fit) && Enum.IsDefined(fit)) Fit = fit;
                    else if (k == "font" && v.Length > 0) Font = v;
                }
                return;
            }
        }
        catch { }
        try { string s = File.ReadAllText(Path.Combine(LegacyDir, "language.txt")).Trim(); if (s is "ar" or "en") Lang = s; } catch { }
        try { string s = File.ReadAllText(Path.Combine(LegacyDir, "language.txt.theme")).Trim(); if (s is "light" or "dark") Theme = s; } catch { }
    }

    public static void Save(string? file = null)
    {
        file ??= FilePath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, $"lang={Lang ?? ""}\r\ntheme={Theme ?? ""}\r\ninvisible={(Invisible ? 1 : 0)}\r\nfont={Font ?? ""}\r\nfit={Fit}\r\n");
        }
        catch { }
    }
}
