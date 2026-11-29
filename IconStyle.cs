using System.Drawing.Drawing2D;
using System.Globalization;

namespace FolderIcon;

// Optional look applied to every icon made from a picture: size inside the icon, corner roundness, a border, a background colour
// behind transparent pixels, a soft shadow and a gloss. It runs inside the same code as the real icon frames, so previews match the result.
public static class IconStyle
{
    public static int Scale = 100, Radius = 0, Border = 0; public static Color BorderColor = Color.White; public static Color? Back; public static bool Shadow, Gloss;
    // Colour adjustments, -50..50 (saturation -100..100; -100 = black and white). 0 = unchanged.
    public static int Brightness, Contrast, Saturation;
    public static bool IsDefault => Scale >= 100 && Radius == 0 && Border == 0 && Back == null && !Shadow && !Gloss && Brightness == 0 && Contrast == 0 && Saturation == 0;
    public static void Reset() { Scale = 100; Radius = 0; Border = 0; BorderColor = Color.White; Back = null; Shadow = false; Gloss = false; Brightness = Contrast = Saturation = 0; }
    public static string Serialize() => string.Join("|", Scale, Radius, Border, BorderColor.ToArgb().ToString("X8"), Back == null ? "none" : Back.Value.ToArgb().ToString("X8"), Shadow ? 1 : 0, Gloss ? 1 : 0, Brightness, Contrast, Saturation);
    public static void Load(string? v)
    {
        Reset(); if (string.IsNullOrEmpty(v)) return;
        try
        {
            var p = v.Split('|'); if (p.Length < 7) return;
            int sc = Math.Clamp(int.Parse(p[0]), 40, 100), ra = Math.Clamp(int.Parse(p[1]), 0, 50), bo = Math.Clamp(int.Parse(p[2]), 0, 12);
            var bc = Color.FromArgb(int.Parse(p[3], NumberStyles.HexNumber)); Color? back = p[4] == "none" ? null : Color.FromArgb(int.Parse(p[4], NumberStyles.HexNumber));
            if (p.Length >= 10) { Brightness = Math.Clamp(int.Parse(p[7]), -50, 50); Contrast = Math.Clamp(int.Parse(p[8]), -50, 50); Saturation = Math.Clamp(int.Parse(p[9]), -100, 100); }
            Scale = sc; Radius = ra; Border = bo; BorderColor = bc; Back = back; Shadow = p[5] == "1"; Gloss = p[6] == "1";
        }
        catch { Reset(); }
    }
    public static void Template(string name)
    {
        Reset();
        switch (name)
        {
            case "circle": Radius = 50; break;
            case "rounded": Radius = 22; break;
            case "shadow": Scale = 86; Radius = 14; Shadow = true; break;
            case "gloss": Radius = 22; Gloss = true; break;
        }
    }
    // Saturation, contrast and brightness as one colour matrix (alpha is kept).
    static System.Drawing.Imaging.ColorMatrix Matrix()
    {
        float s = 1f + Saturation / 100f, c = 1f + Contrast / 50f * .6f, b = Brightness / 100f * 1.0f;
        const float lr = .3086f, lg = .6094f, lb = .0820f; float sr = (1 - s) * lr, sg = (1 - s) * lg, sb = (1 - s) * lb;
        float t = (1f - c) / 2f + b;
        return new System.Drawing.Imaging.ColorMatrix(new[] {
            new[] { c * (sr + s), c * sr, c * sr, 0f, 0f },
            new[] { c * sg, c * (sg + s), c * sg, 0f, 0f },
            new[] { c * sb, c * sb, c * (sb + s), 0f, 0f },
            new[] { 0f, 0f, 0f, 1f, 0f },
            new[] { t, t, t, 0f, 1f } });
    }
    static GraphicsPath Round(RectangleF r, float rad)
    {
        var gp = new GraphicsPath(); float d = Math.Min(Math.Min(rad * 2, r.Width), r.Height);
        if (d < 1) { gp.AddRectangle(r); return gp; }
        gp.AddArc(r.X, r.Y, d, d, 180, 90); gp.AddArc(r.Right - d, r.Y, d, d, 270, 90); gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90); gp.CloseFigure(); return gp;
    }
    // Returns a new bitmap of the same size. The caller disposes both.
    public static Bitmap Apply(Bitmap square, int size)
    {
        if (IsDefault) return new Bitmap(square);
        var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp); g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float box = size * Scale / 100f * (Shadow ? .94f : 1f); float x = (size - box) / 2f, y = (size - box) / 2f - (Shadow ? size * .015f : 0);
        var outer = new RectangleF(x, y, box, box); float rad = box * Radius / 100f;
        float bw = Border == 0 ? 0 : Math.Max(1f, box * Border / 100f);
        using var shape = Round(outer, rad);
        if (Shadow)
            for (int i = 1; i <= 5; i++) { using var sp = Round(new RectangleF(x - i * size * .004f, y + i * size * .008f, box + i * size * .008f, box + i * size * .008f), rad + i * size * .004f); using var sb = new SolidBrush(Color.FromArgb(26, 0, 0, 0)); g.FillPath(sb, sp); }
        if (Back != null) { using var bb = new SolidBrush(Back.Value); g.FillPath(bb, shape); }
        var inner = new RectangleF(x + bw, y + bw, box - 2 * bw, box - 2 * bw);
        using (var ip = Round(inner, Math.Max(0, rad - bw))) { var st = g.Save(); g.SetClip(ip); 
        {
            if (Brightness == 0 && Contrast == 0 && Saturation == 0) g.DrawImage(square, inner);
            else using (var ia = new System.Drawing.Imaging.ImageAttributes()) { ia.SetColorMatrix(Matrix()); g.DrawImage(square, new Rectangle((int)Math.Round(inner.X), (int)Math.Round(inner.Y), (int)Math.Round(inner.Width), (int)Math.Round(inner.Height)), 0, 0, square.Width, square.Height, GraphicsUnit.Pixel, ia); }
            g.Restore(st);
        }
        }
        if (Gloss)
        {
            var st = g.Save(); g.SetClip(shape); var top = new RectangleF(x, y, box, box * .55f);
            using (var lg = new LinearGradientBrush(new RectangleF(x, y, box, box * .56f), Color.FromArgb(105, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f)) g.FillRectangle(lg, top);
            g.Restore(st);
        }
        if (bw > 0) { using var pen = new Pen(BorderColor, bw) { Alignment = PenAlignment.Inset }; g.DrawPath(pen, shape); }
        return bmp;
    }
}
