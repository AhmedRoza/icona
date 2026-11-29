namespace FolderIcon;

// Tiny key=value settings file: icona-data\icona.ini next to the exe. Nothing is written elsewhere.
public static class AppSettings
{
    public static string? Lang, Theme, Font;
    public static bool Invisible = true, PermanentDelete;
    public static string RenameWords = "";
    public static ImageFit Fit = ImageFit.Stretch;
    static string? path;
    public static string FilePath(string? exeDir = null)
    {
        bool cache = exeDir == null;
        if (path != null && cache) return path;
        string chosen = Path.Combine(DataDir.PathFor(exeDir), "icona.ini");
        // 1.2.1 and older kept icona.ini beside the exe: move it into icona-data (once)
        string old = Path.Combine(exeDir ?? DataDir.ExeDir, "icona.ini");
        try { if (File.Exists(old) && !File.Exists(chosen) && DataDir.Ensure(exeDir)) File.Move(old, chosen); } catch { }
        if (cache) path = chosen;
        return chosen;
    }

    public static void Load(string? file = null)
    {
        Lang = null; Theme = null; Font = null; Invisible = true; PermanentDelete = false; RenameWords = ""; IconStyle.Reset(); Fit = ImageFit.Stretch;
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
                    else if (k == "style") IconStyle.Load(v);
                    else if (k == "permanent") PermanentDelete = v == "1";
                    else if (k == "rnwords") RenameWords = v;
                    else if (k == "fit" && Enum.TryParse<ImageFit>(v, true, out var fit) && Enum.IsDefined(fit)) Fit = fit;
                    else if (k == "font" && v.Length > 0) Font = v;
                }
                return;
            }
        }
        catch { }
    }

    public static void Save(string? file = null)
    {
        file ??= FilePath();
        try
        {
            if (file == path && !DataDir.Ensure()) return; // read-only location: reported once at startup
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, $"lang={Lang ?? ""}\r\ntheme={Theme ?? ""}\r\ninvisible={(Invisible ? 1 : 0)}\r\nfont={Font ?? ""}\r\nstyle={IconStyle.Serialize()}\r\npermanent={(PermanentDelete ? 1 : 0)}\r\nrnwords={RenameWords.Replace("\r", " ").Replace("\n", " ")}\r\nfit={Fit}\r\n");
        }
        catch { }
    }
}
