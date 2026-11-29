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
            if(process!=null){using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(15));try{await process.WaitForExitAsync(limit.Token);utilityRan=process.ExitCode==0;}catch(OperationCanceledException){try{process.Kill();}catch{}}}
        }
        SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
        return utilityRan;
    }
    // Closes and reopens Windows Explorer (taskbar and open folder windows). Windows normally restarts it by itself; start it if it did not.
    public static async Task Restart()
    {
        foreach(var p in Process.GetProcessesByName("explorer")){try{p.Kill();p.WaitForExit(3000);}catch{}finally{p.Dispose();}}
        for(int i=0;i<12;i++){await Task.Delay(250);var running=Process.GetProcessesByName("explorer");bool any=running.Length>0;foreach(var p in running)p.Dispose();if(any)return;}
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot")??@"C:\Windows","explorer.exe")){UseShellExecute=true});
    }
    [DllImport("shell32.dll")]static extern void SHChangeNotify(uint id,uint flags,IntPtr first,IntPtr second);
}
