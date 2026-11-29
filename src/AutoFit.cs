using System.Drawing.Imaging;

namespace FolderIcon;

public sealed record AutoChoice(ImageFit Fit, string En, string Ar);

// "Auto" fit: looks at the picture and picks one of the other fit modes. Fixed rules, no guessing at faces or objects.
public static class AutoFit
{
    public static AutoChoice Choose(Bitmap image)
    {
        int w = image.Width, h = image.Height, big = Math.Max(w, h), small = Math.Min(w, h);
        double aspect = (double)big / Math.Max(1, small);
        // Work on a copy of at most 96 px so big photos are analysed fast.
        double s = Math.Min(1.0, 96.0 / big);
        int sw = Math.Max(1, (int)Math.Round(w * s)), sh = Math.Max(1, (int)Math.Round(h * s));
        using var tmp = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(tmp)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; g.DrawImage(image, 0, 0, sw, sh); }
        var luma = new double[sw * sh]; int clear = 0;
        var data = tmp.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[Math.Abs(data.Stride) * sh];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            for (int y = 0; y < sh; y++) for (int x = 0; x < sw; x++)
            {
                int i = y * data.Stride + x * 4; byte b = bytes[i], gg = bytes[i + 1], r = bytes[i + 2], a = bytes[i + 3];
                luma[y * sw + x] = (0.299 * r + 0.587 * gg + 0.114 * b) * a / 255.0;
                if (a < 200) clear++;
            }
        }
        finally { tmp.UnlockBits(data); }
        double transparent = (double)clear / (sw * sh);

        if (big < 128)
            return new(ImageFit.AsIs, "small picture, kept at its own size (no enlarging)", "صورة صغيرة، بتفضل بحجمها (من غير تكبير)");
        if (transparent >= 0.04)
            return aspect < 1.05
                ? new(ImageFit.Stretch, "square picture with see-through parts, nothing cut", "صورة مربعة فيها أجزاء شفافة، من غير قص")
                : new(ImageFit.Center, "picture with see-through parts, kept whole", "صورة فيها أجزاء شفافة، بتفضل كاملة");
        if (aspect > 1.9)
            return new(ImageFit.Center, "very wide or tall picture, cropping would remove most of it", "صورة طويلة أو عريضة جداً، القص هيشيل معظمها");

        // Mean edge strength (how much is going on) inside a rectangle.
        double Detail(int x0, int y0, int x1, int y1)
        {
            double sum = 0; int n = 0;
            for (int y = Math.Max(1, y0); y < Math.Min(sh - 1, y1); y++)
                for (int x = Math.Max(1, x0); x < Math.Min(sw - 1, x1); x++)
                { sum += Math.Abs(luma[y * sw + x + 1] - luma[y * sw + x - 1]) + Math.Abs(luma[(y + 1) * sw + x] - luma[(y - 1) * sw + x]); n++; }
            return n == 0 ? 0 : sum / n;
        }
        int side = Math.Min(sw, sh), cx0 = (sw - side) / 2, cy0 = (sh - side) / 2;
        double centre = Detail(cx0, cy0, cx0 + side, cy0 + side);

        if (aspect < 1.08)
        {
            int q = Math.Max(2, side / 4);
            double corners = (Detail(0, 0, q, q) + Detail(sw - q, 0, sw, q) + Detail(0, sh - q, q, sh) + Detail(sw - q, sh - q, sw, sh)) / 4;
            if (centre >= 3 && corners < 0.4 * centre)
                return new(ImageFit.Circle, "subject in the middle with plain corners, round icon", "الموضوع في النص والأركان فاضية، أيقونة دايرة");
            return new(ImageFit.Stretch, "square picture, nothing cut", "صورة مربعة، من غير قص");
        }

        double lost = 1.0 - 1.0 / aspect; // share of the picture that Crop would remove
        if (lost <= 0.25)
            return new(ImageFit.Crop, "almost square, only thin edges are cut", "قريبة من المربع، بيتقص أطراف رفيعة بس");
        bool wide = w >= h;
        double bands = wide ? (Detail(0, 0, cx0, sh) * cx0 + Detail(cx0 + side, 0, sw, sh) * (sw - cx0 - side)) / Math.Max(1, sw - side)
                            : (Detail(0, 0, sw, cy0) * cy0 + Detail(0, cy0 + side, sw, sh) * (sh - cy0 - side)) / Math.Max(1, sh - side);
        if (bands < 0.5 * Math.Max(centre, 2))
            return new(ImageFit.Crop, "the parts that get cut are plain background", "الأجزاء اللي بتتقص خلفية سادة");
        return new(ImageFit.Center, "cropping would cut real content, so the whole picture is kept", "القص هيشيل جزء مهم، فالصورة بتفضل كاملة");
    }
}
