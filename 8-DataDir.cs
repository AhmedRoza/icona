using System.Reflection;
using System.Runtime.InteropServices;
namespace FolderIcon;

// Everything icona writes lives in one folder next to the exe: "icona-data". Nothing goes to
// AppData, Temp or the user profile. If the exe sits in a read-only place we say so; we never
// quietly write to C: instead.
public static class DataDir
{
    public const string Name = "icona-data";
    public static string ExeDir => Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
    public static string PathFor(string? exeDir = null) => Path.Combine(exeDir ?? ExeDir, Name);
    public static string? Error { get; private set; }

    // Creates the folder (only when something is written) and proves it is writable.
    public static bool Ensure(string? exeDir = null)
    {
        try
        {
            string d = PathFor(exeDir);
            Directory.CreateDirectory(d);
            string probe = Path.Combine(d, ".w-" + Guid.NewGuid().ToString("N"));
            File.WriteAllBytes(probe, [0]); File.Delete(probe);
            return true;
        }
        catch (Exception ex) { Error = ex.Message; return false; }
    }
    // Writable check that creates nothing (used at startup so a plain launch leaves no folder).
    public static bool CanCreate(string? exeDir = null)
    {
        string dir = exeDir ?? ExeDir;
        try
        {
            string d = PathFor(exeDir);
            string target = Directory.Exists(d) ? d : dir;
            string probe = Path.Combine(target, ".w-" + Guid.NewGuid().ToString("N"));
            File.WriteAllBytes(probe, [0]); File.Delete(probe);
            return true;
        }
        catch (Exception ex) { Error = ex.Message; return false; }
    }

    // The WEBP decoder is a small native DLL stored inside the exe. It is written to icona-data
    // the first time a WEBP picture is opened (never to %TEMP%) and loaded from there.
    static IntPtr webp;
    public static void InstallResolver() =>
        NativeLibrary.SetDllImportResolver(typeof(DataDir).Assembly, (name, asm, path) =>
        {
            if (!name.Equals("foldericon-webp.dll", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;
            if (webp != IntPtr.Zero) return webp;
            if (!Ensure()) throw new IOException("icona needs a writable folder next to the exe to open WEBP pictures (" + PathFor() + "): " + Error);
            string file = Path.Combine(PathFor(), "foldericon-webp.dll");
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("foldericon-webp.dll")!;
            if (!File.Exists(file) || new FileInfo(file).Length != s.Length)
            {
                string tmp = file + ".tmp";
                using (var o = File.Create(tmp)) s.CopyTo(o);
                File.Move(tmp, file, true);
            }
            return webp = NativeLibrary.Load(file);
        });
}
