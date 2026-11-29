using System.Text.Json;

namespace FolderIcon;

// History of the last folder changes, so the last one can be taken back. Folder icon changes keep the folder's previous
// icon and desktop.ini; folders and video folders that icona created are removed again (only if still holding nothing but icona's files).
// Audio and cover-art edits change the file itself and are not part of this history.
public sealed class UndoItem
{
    public string Kind { get; set; } = "";            // restore | created | video | rename
    public string Folder { get; set; } = "";
    public FolderEngine.Backup? Backup { get; set; }  // restore
    public string? Png { get; set; }                  // picture saved by a Reset, removed again on undo
    public string? VideoFrom { get; set; }            // video: where the file was before
    public string? VideoNow { get; set; }             // video: where it is now
}
public sealed class UndoEntry
{
    public string Label { get; set; } = ""; public DateTime At { get; set; } public List<UndoItem> Items { get; set; } = new();
}

public static class UndoLog
{
    public const int Max = 10;
    public static string? PathOverride;
    // Set when the history could not be read or saved; the main window shows it once and clears it.
    public static string? LastError;
    static string FilePath => PathOverride ?? Path.Combine(DataDir.PathFor(), "undo.json");
    public static List<UndoEntry> Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<List<UndoEntry>>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception ex)
        {   // an unreadable history is kept as undo.json.bad (never overwritten silently) and the user is told
            try { File.Move(FilePath, FilePath + ".bad", true); } catch { }
            LastError = "The undo history could not be read and was set aside as undo.json.bad (" + ex.Message + ")";
        }
        return new();
    }
    static void Save(List<UndoEntry> list)
    {
        try
        {
            if (list.Count == 0) { if (File.Exists(FilePath)) File.Delete(FilePath); try { var d = Path.GetDirectoryName(FilePath)!; if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { } return; }
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string tmp = FilePath + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(list)); File.Move(tmp, FilePath, true);
        }
        catch (Exception ex) { LastError = "The undo history could not be saved: " + ex.Message; }
    }
    public static int Count => Load().Count;
    public static UndoEntry? Last => Load().LastOrDefault();
    public static void Add(string label, IEnumerable<UndoItem> items)
    {
        var its = items.ToList(); if (its.Count == 0) return;
        var list = Load(); list.Add(new UndoEntry { Label = label, At = DateTime.Now, Items = its });
        while (list.Count > Max) list.RemoveAt(0);
        Save(list);
    }
    public static void Clear() => Save(new());

    // Puts the last change back. Returns the folders it could not restore (with the reason); the entry is dropped either way once it ran.
    public static (int done, List<string> problems, string label)? UndoLast()
    {
        var list = Load(); if (list.Count == 0) return null;
        var e = list[^1]; int done = 0; var problems = new List<string>();
        foreach (var it in Enumerable.Reverse(e.Items))
        {
            string name = Path.GetFileName(it.Folder.TrimEnd('\\', '/')); if (name.All(c => c == '\u00A0')) name = "(no name)";
            try
            {
                switch (it.Kind)
                {
                    case "restore":
                        FolderEngine.RestoreBackup(it.Backup!); if (it.Png != null && File.Exists(it.Png)) File.Delete(it.Png); break;
                    case "rename":
                    {
                        bool isDir = Directory.Exists(it.VideoNow!), isFile = File.Exists(it.VideoNow!);
                        if (!isDir && !isFile) throw new IOException("the renamed item is gone or was renamed again");
                        bool caseOnly = string.Equals(it.VideoNow, it.VideoFrom, StringComparison.OrdinalIgnoreCase);
                        if (!caseOnly && (File.Exists(it.VideoFrom!) || Directory.Exists(it.VideoFrom!))) throw new IOException("something with the old name exists again, so it stays as it is");
                        if (caseOnly)
                        {
                            string tmp = it.VideoNow! + ".icona-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                            if (isDir) { Directory.Move(it.VideoNow!, tmp); Directory.Move(tmp, it.VideoFrom!); } else { File.Move(it.VideoNow!, tmp); File.Move(tmp, it.VideoFrom!); }
                        }
                        else if (isDir) Directory.Move(it.VideoNow!, it.VideoFrom!); else File.Move(it.VideoNow!, it.VideoFrom!);
                        break;
                    }
                    case "created": RemoveCreated(it.Folder); break;
                    case "video":
                        if (it.VideoNow != null && File.Exists(it.VideoNow))
                        {
                            if (File.Exists(it.VideoFrom!)) throw new IOException("A file with the video's old name exists again, so the video stays where it is.");
                            File.Move(it.VideoNow, it.VideoFrom!);
                        }
                        RemoveCreated(it.Folder); break;
                }
                done++;
            }
            catch (Exception ex) { problems.Add(name + ": " + ex.Message); }
        }
        list.RemoveAt(list.Count - 1); Save(list);
        return (done, problems, e.Label);
    }
    static void RemoveCreated(string folder)
    {
        if (!Directory.Exists(folder)) return;
        var names = Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName).ToList();
        if (names.Any(n => !n!.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) && !n.Equals("folder.ico", StringComparison.OrdinalIgnoreCase)))
            throw new IOException("The folder now holds other files, so it was kept.");
        foreach (var n in names) { string f = Path.Combine(folder, n!); File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
        File.SetAttributes(folder, FileAttributes.Normal); Directory.Delete(folder);
        FolderEngine.Notify(folder, true);
    }
}
