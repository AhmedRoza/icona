namespace FolderIcon;

// Many folders at once: every folder takes its icon from a picture inside it.
public sealed record BatchResult(List<string> Applied, List<string> Skipped, List<string> Errors, List<UndoItem> Undo);

public static class BatchFolders
{
    static readonly string[] Pictures = [".png", ".jpg", ".jpeg", ".webp", ".ico"];
    // The picture named "cover" if there is one, otherwise the first picture by name. folder.ico itself is never used.
    public static string? PickImage(string folder)
    {
        var files = Directory.EnumerateFiles(folder).Where(f => Pictures.Contains(Path.GetExtension(f).ToLowerInvariant()) && !Path.GetFileName(f).Equals("folder.ico", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToList();
        return files.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).Equals("cover", StringComparison.OrdinalIgnoreCase)) ?? files.FirstOrDefault();
    }
    public static string Short(string folder) { string n = Path.GetFileName(folder.TrimEnd('\\', '/')); return n.Length == 0 || n.All(c => c == '\u00A0') ? folder : n; }

    public static BatchResult Run(IEnumerable<string> folders, ImageFit fit)
    {
        var r = new BatchResult(new(), new(), new(), new());
        foreach (var f in folders.Select(x => x.TrimEnd('\\', '/')).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string name = Short(f);
            try
            {
                if (!Directory.Exists(f)) { r.Errors.Add(name + ": not a folder"); continue; }
                string? img = PickImage(f);
                if (img == null) { r.Skipped.Add(name); continue; }
                var backup = FolderEngine.TakeBackup(f);
                FolderEngine.Apply(f, ImageConverter.ToIcon(img, fit));
                r.Undo.Add(new UndoItem { Kind = "restore", Folder = f, Backup = backup });
                r.Applied.Add(name);
            }
            catch (Exception e) { r.Errors.Add(name + ": " + e.Message); }
        }
        return r;
    }

    // Preview for the confirmation: which folders will change and which have no picture.
    public static (int withImage, List<string> without) Plan(IEnumerable<string> folders)
    {
        int ok = 0; var none = new List<string>();
        foreach (var f in folders.Where(Directory.Exists)) { string? i; try { i = PickImage(f); } catch { i = null; } if (i == null) none.Add(Short(f)); else ok++; }
        return (ok, none);
    }

    // Saves the picture of each folder's current icon as PNG into one destination folder (never overwrites).
    public static (List<string> saved, List<string> problems) ExportPng(IEnumerable<string> folders, string? singleFile, string destFolder)
    {
        var saved = new List<string>(); var problems = new List<string>(); int n = 0;
        foreach (var f in folders)
        {
            string name = Short(f); n++;
            try
            {
                byte[]? ico = FolderEngine.ReadIconFile(f);
                if (ico == null) { problems.Add(name + ": no custom .ico icon on this folder"); continue; }
                byte[] png = FolderEngine.IconToPng(ico);
                string path = singleFile ?? Path.Combine(destFolder, FolderEngine.SafeName(name == f ? "icon-" + n : name) + ".png");
                if (singleFile == null)
                    for (int i = 2; File.Exists(path); i++) path = Path.Combine(destFolder, FolderEngine.SafeName(name) + " (" + i + ").png");
                File.WriteAllBytes(path, png); saved.Add(path);
            }
            catch (Exception e) { problems.Add(name + ": " + e.Message); }
        }
        return (saved, problems);
    }
}
