using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace FolderIcon;
public static class IconExtractor
{
    public static byte[] Extract(string path)
    {
        if(!File.Exists(path))throw new FileNotFoundException("Program file not found.",path);
        var frames=new List<byte[]>();int[] sizes=[16,24,32,48,64,128,256];
        foreach(int size in sizes)
        {
            var handles=new IntPtr[1];var ids=new uint[1];
            uint count=PrivateExtractIconsW(path,0,size,size,handles,ids,1,0);
            if(count==0||count==uint.MaxValue||handles[0]==IntPtr.Zero)throw new InvalidDataException("No usable icon was found in this EXE or DLL.");
            try
            {
                using var icon=Icon.FromHandle(handles[0]);using var bitmap=icon.ToBitmap();
                using var square=ImageConverter.RenderSquare(bitmap,size,ImageFit.Stretch);
                using var png=new MemoryStream();square.Save(png,ImageFormat.Png);frames.Add(png.ToArray());
            }
            finally{DestroyIcon(handles[0]);}
        }
        using var output=new MemoryStream();using var writer=new BinaryWriter(output);
        writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);int offset=6+sizes.Length*16;
        for(int i=0;i<sizes.Length;i++){writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(frames[i].Length);writer.Write(offset);offset+=frames[i].Length;}
        foreach(var frame in frames)writer.Write(frame);
        byte[] result=output.ToArray();ImageConverter.ValidateIco(result);return result;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern uint PrivateExtractIconsW(string file,int index,int cx,int cy,IntPtr[] handles,uint[] ids,uint count,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr handle);
}
