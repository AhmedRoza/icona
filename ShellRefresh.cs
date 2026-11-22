using System.Diagnostics;
using System.Runtime.InteropServices;
namespace FolderIcon;
public static class ShellRefresh
{
    public static async Task<bool> Run()
    {
        bool utilityRan=false;string utility=Path.Combine(Environment.SystemDirectory,"ie4uinit.exe");
        if(File.Exists(utility))
        {
            using var process=Process.Start(new ProcessStartInfo(utility,"-show"){UseShellExecute=false,CreateNoWindow=true});
            if(process!=null){using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(15));await process.WaitForExitAsync(limit.Token);utilityRan=process.ExitCode==0;}
        }
        SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
        return utilityRan;
    }
    [DllImport("shell32.dll")]static extern void SHChangeNotify(uint id,uint flags,IntPtr first,IntPtr second);
}
