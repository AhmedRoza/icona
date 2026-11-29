using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace FolderIcon;

// The numeric order is the order shown in the app: Center, Stretch, Circle, Crop, Auto, As is. Settings are saved by name.
public enum ImageFit { Center, Stretch, Circle, Crop, Auto, AsIs }

public static class ImageConverter
{
    public static readonly ImageFit[] Order = [ImageFit.Center, ImageFit.Stretch, ImageFit.Circle, ImageFit.Crop, ImageFit.Auto, ImageFit.AsIs];
    static ImageConverter() => DataDir.InstallResolver();
    public static readonly string[] Extensions = [".ico", ".png", ".jpg", ".jpeg", ".webp", ".exe", ".dll"];
    public static bool IsSupported(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());
    public static byte[] ToIcon(string path, ImageFit fit=ImageFit.Stretch)
    {
        if (!IsSupported(path)) throw new InvalidDataException("Use ICO, PNG, JPG, WEBP, EXE or DLL.");
        if(Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(path).Equals(".dll",StringComparison.OrdinalIgnoreCase))return IconExtractor.Extract(path);
        if (new FileInfo(path).Length > 64L*1024*1024) throw new InvalidDataException("Image exceeds the 64 MB safety limit.");
        if (Path.GetExtension(path).Equals(".ico",StringComparison.OrdinalIgnoreCase))
        {
            byte[] ico = File.ReadAllBytes(path); ValidateIco(ico);
            using var stream = new MemoryStream(ico); using var check = new Icon(stream);
            return ico;
        }
        using Bitmap image = LoadBitmap(path);
        return FromBitmap(image, fit);
    }
    // Same icon frames as ToIcon, from a picture that is already loaded (used by the Style window).
    public static byte[] FromBitmap(Bitmap image, ImageFit fit)
    {
        if (fit == ImageFit.Auto) fit = AutoFit.Choose(image).Fit;
        using var output = new MemoryStream(); using var writer = new BinaryWriter(output);
        int[] sizes = [16,24,32,48,64,128,256];
        var frames = new List<byte[]>();
        Bitmap? pad = null;
        if (fit == ImageFit.AsIs)
        {
            // No stretch, no crop, no enlarging: the pixels stay as they are on a transparent square.
            int side = Math.Max(image.Width, image.Height);
            if (side > 256) { pad = SquarePad(image, side); var shrunk = RenderSquare(pad, 256, ImageFit.Stretch); pad.Dispose(); pad = shrunk; side = 256; }
            else pad = SquarePad(image, side);
            sizes = AsIsSizes(side);
        }
        foreach(int size in sizes)
        {
            using var square = pad != null ? (size == pad.Width ? new Bitmap(pad) : RenderSquare(pad,size,ImageFit.Stretch)) : RenderSquare(image,size,fit);
            using var styled=IconStyle.Apply(square,square.Width);
            using var png=new MemoryStream(); styled.Save(png,ImageFormat.Png); frames.Add(png.ToArray());
        }
        pad?.Dispose();
        writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)sizes.Length);
        int offset=6+sizes.Length*16;
        for(int i=0;i<sizes.Length;i++)
        {
            writer.Write((byte)(sizes[i]==256?0:sizes[i])); writer.Write((byte)(sizes[i]==256?0:sizes[i]));
            writer.Write((byte)0); writer.Write((byte)0); writer.Write((ushort)1); writer.Write((ushort)32);
            writer.Write(frames[i].Length); writer.Write(offset); offset+=frames[i].Length;
        }
        foreach(var frame in frames) writer.Write(frame);
        return output.ToArray();
    }
    // Small preview of how a fit mode renders this image (same code path as the real icon frames).
    public static Bitmap Preview(Bitmap image,int size,ImageFit fit)
    {
        if(fit==ImageFit.Auto)fit=AutoFit.Choose(image).Fit;
        int max=Math.Max(image.Width,image.Height);
        Bitmap work=image;Bitmap? tmp=null;
        if(max>256){double s=256.0/max;tmp=new Bitmap(Math.Max(1,(int)(image.Width*s)),Math.Max(1,(int)(image.Height*s)),PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(tmp)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(image,0,0,tmp.Width,tmp.Height);}work=tmp;}
        try
        {
            Bitmap raw;
            if(fit==ImageFit.AsIs){using var pad=SquarePad(work,Math.Max(work.Width,work.Height));raw=RenderSquare(pad,size,ImageFit.Stretch);}
            else raw=RenderSquare(work,size,fit);
            if(IconStyle.IsDefault)return raw;
            using(raw)return IconStyle.Apply(raw,raw.Width);
        }
        finally{tmp?.Dispose();}
    }
    public static int[] AsIsSizes(int side)
    {
        var list = new List<int>();
        foreach (int n in new[]{16,24,32,48,64,128,256}) if (n < side) list.Add(n);
        list.Add(side); return list.ToArray();
    }
    public static Bitmap SquarePad(Bitmap image,int side)
    {
        var pad=new Bitmap(side,side,PixelFormat.Format32bppArgb);
        using var g=Graphics.FromImage(pad);g.Clear(Color.Transparent);
        g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
        int x=(side-image.Width)/2,y=(side-image.Height)/2;
        g.DrawImage(image,new Rectangle(x,y,image.Width,image.Height),0,0,image.Width,image.Height,GraphicsUnit.Pixel);
        return pad;
    }
    public static Bitmap RenderSquare(Bitmap image,int size,ImageFit fit)
    {
        if(fit==ImageFit.Circle)
        {
            // Centre square crop, then an anti-aliased round mask; the corners stay transparent.
            using var sq=RenderSquare(image,size,ImageFit.Crop);
            var round=new Bitmap(size,size,PixelFormat.Format32bppArgb);
            using var gr=Graphics.FromImage(round);
            gr.Clear(Color.Transparent);gr.SmoothingMode=SmoothingMode.AntiAlias;gr.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using var tex=new TextureBrush(sq);
            gr.FillEllipse(tex,0.5f,0.5f,size-1f,size-1f);
            return round;
        }
        var square=new Bitmap(size,size,PixelFormat.Format32bppArgb);
        using var g=Graphics.FromImage(square);
        g.Clear(Color.Transparent);g.CompositingQuality=CompositingQuality.HighQuality;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        var dest=new Rectangle(0,0,size,size);var src=new RectangleF(0,0,image.Width,image.Height);
        if(fit==ImageFit.Center)
        {
            double scale=Math.Min((double)size/image.Width,(double)size/image.Height);
            int w=Math.Max(1,(int)Math.Round(image.Width*scale)),h=Math.Max(1,(int)Math.Round(image.Height*scale));
            dest=new Rectangle((size-w)/2,(size-h)/2,w,h);
        }
        else if(fit==ImageFit.Crop)
        {
            int side=Math.Min(image.Width,image.Height);
            src=new RectangleF((image.Width-side)/2f,(image.Height-side)/2f,side,side);
        }
        using var attr=new ImageAttributes();attr.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(image,dest,src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,attr);
        return square;
    }
    public static void ValidateIco(byte[] bytes)
    {
        if(bytes.Length<22||BitConverter.ToUInt16(bytes,0)!=0||BitConverter.ToUInt16(bytes,2)!=1)throw new InvalidDataException("Invalid ICO header.");
        int count=BitConverter.ToUInt16(bytes,4);
        if(count<1||count>1024||6L+16L*count>bytes.Length)throw new InvalidDataException("Invalid ICO directory.");
        for(int i=0;i<count;i++)
        {
            uint len=BitConverter.ToUInt32(bytes,6+i*16+8), off=BitConverter.ToUInt32(bytes,6+i*16+12);
            if(len==0||off<6+16*count||(ulong)off+len>(ulong)bytes.Length)throw new InvalidDataException("Truncated ICO frame.");
        }
    }
    public static Bitmap LoadForCover(string path)=>LoadBitmap(path);
    // A picture or a ready icon (ICO, EXE, DLL) as one bitmap: the biggest icon frame is used.
    public static Bitmap LoadForEdit(string path)
    {
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext is ".ico" or ".exe" or ".dll")
        {
            byte[] ico=ToIcon(path);
            using var ms=new MemoryStream(ico);using var icon=new Icon(ms,new Size(256,256));
            using var bmp=icon.ToBitmap();return new Bitmap(bmp);
        }
        if(!IsSupported(path))throw new InvalidDataException("Use ICO, PNG, JPG, WEBP, EXE or DLL.");
        if(new FileInfo(path).Length>64L*1024*1024)throw new InvalidDataException("Image exceeds the 64 MB safety limit.");
        return LoadBitmap(path);
    }
    static Bitmap LoadBitmap(string path)
    {
        if(Path.GetExtension(path).Equals(".webp",StringComparison.OrdinalIgnoreCase))return LoadWebP(path);
        using var src=Image.FromFile(path);
        CheckSize(src.Width,src.Height);
        // Respect camera orientation without stretching the image.
        try
        {
            if(src.PropertyIdList.Contains(0x112))
            {
                int orientation=src.GetPropertyItem(0x112)!.Value![0];
                RotateFlipType type=orientation switch {2=>RotateFlipType.RotateNoneFlipX,3=>RotateFlipType.Rotate180FlipNone,4=>RotateFlipType.Rotate180FlipX,5=>RotateFlipType.Rotate90FlipX,6=>RotateFlipType.Rotate90FlipNone,7=>RotateFlipType.Rotate270FlipX,8=>RotateFlipType.Rotate270FlipNone,_=>RotateFlipType.RotateNoneFlipNone};
                src.RotateFlip(type);
            }
        }catch(ArgumentException){}
        return new Bitmap(src);
    }
    static void CheckSize(int w,int h) {if(w<1||h<1||(long)w*h>48_000_000)throw new InvalidDataException("Image exceeds the 48 megapixel safety limit.");}
    static Bitmap LoadWebP(string path)
    {
        byte[] input=File.ReadAllBytes(path);
        if(FI_WebPInfo(input,(nuint)input.Length,out int w,out int h)==0)throw new InvalidDataException("Invalid WEBP image.");
        CheckSize(w,h);
        var bitmap=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        try
        {
            var data=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try {if(FI_WebPDecode(input,(nuint)input.Length,data.Scan0,(nuint)(Math.Abs(data.Stride)*h),data.Stride)==0)throw new InvalidDataException("WEBP decoding failed.");}
            finally{bitmap.UnlockBits(data);}
            return bitmap;
        }
        catch {bitmap.Dispose();throw;}
    }
    [DllImport("foldericon-webp.dll",CallingConvention=CallingConvention.Cdecl)] static extern int FI_WebPInfo(byte[] data,nuint size,out int w,out int h);
    [DllImport("foldericon-webp.dll",CallingConvention=CallingConvention.Cdecl)] static extern int FI_WebPDecode(byte[] data,nuint size,IntPtr output,nuint length,int stride);
}
