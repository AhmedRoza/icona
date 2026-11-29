using System.Drawing.Drawing2D;

namespace FolderIcon;

// Square, animated drop area. The border ants march and the fill fades in while something hovers or is dragged over it.
public sealed class DropTile : Control
{
    public bool Light, Arabic; public Color Accent = Color.Gold; public string Headline = "", Hint = "";
    public Action<Graphics, Rectangle, Color>? Glyph; public bool Danger, Compact; public Bitmap? Picture;
    bool mouse, drag; float t, phase; readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool DragHot { get => drag; set { drag = value; Kick(); } }
    bool Hot => mouse || drag;
    public DropTile()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.PushButton;
        timer.Tick += (_, _) =>
        {
            float goal = Hot ? 1 : 0; t += (goal - t) * .3f; if (Math.Abs(goal - t) < .03f) t = goal;
            if (Hot) phase += .5f;
            Invalidate(); if (!Hot && t == 0) timer.Stop();
        };
    }
    void Kick() { if (!Ui.Anim) { t = Hot ? 1 : 0; Invalidate(); } else timer.Start(); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); mouse = true; Kick(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); mouse = false; Kick(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); } base.OnKeyDown(e); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    public static void GlyphUndo(Graphics g, Rectangle r, Color c)
    {
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, rad = Math.Min(r.Width, r.Height) * .32f;
        using var p = new Pen(c, Math.Max(2f, r.Width / 16f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawArc(p, cx - rad, cy - rad, rad * 2, rad * 2, -60, 280);
        float ax = cx + (float)Math.Cos(-60 * Math.PI / 180) * rad, ay = cy + (float)Math.Sin(-60 * Math.PI / 180) * rad, s = rad * .62f;
        g.DrawLine(p, ax, ay, ax + s, ay - s * .15f); g.DrawLine(p, ax, ay, ax + s * .1f, ay + s);
    }
    public static void GlyphExport(Graphics g, Rectangle r, Color c)
    {
        using var p = new Pen(c, Math.Max(2f, r.Width / 14f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = r.X + r.Width / 2f, top = r.Y + r.Height * .12f, mid = r.Y + r.Height * .58f, bot = r.Y + r.Height * .86f, hw = r.Width * .22f, tw = r.Width * .34f;
        g.DrawLine(p, cx, top, cx, mid); g.DrawLines(p, new[] { new PointF(cx - hw, mid - hw), new PointF(cx, mid), new PointF(cx + hw, mid - hw) });
        g.DrawLines(p, new[] { new PointF(cx - tw, bot - r.Height * .14f), new PointF(cx - tw, bot), new PointF(cx + tw, bot), new PointF(cx + tw, bot - r.Height * .14f) });
    }
    public static void GlyphMedia(Graphics g, Rectangle r, Color c)
    {
        using var p = new Pen(c, Math.Max(2f, r.Width / 14f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        float w = r.Width * .74f, h = r.Height * .56f, x = r.X + (r.Width - w) / 2, y = r.Y + (r.Height - h) / 2;
        g.DrawRectangle(p, x, y, w, h);
        using var b = new SolidBrush(c); g.FillPolygon(b, new[] { new PointF(x + w * .40f, y + h * .28f), new PointF(x + w * .40f, y + h * .72f), new PointF(x + w * .70f, y + h * .5f) });
    }
    public static void GlyphStack(Graphics g, Rectangle r, Color c)
    {
        using var p = new Pen(c, Math.Max(2f, r.Width / 14f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        float w = r.Width * .5f, h = r.Height * .4f;
        for (int i = 2; i >= 0; i--) { float x = r.X + r.Width * .14f + i * r.Width * .12f, y = r.Y + r.Height * .1f + i * r.Height * .17f; g.DrawRectangle(p, x, y, w, h); }
    }
    public static void GlyphLyrics(Graphics g, Rectangle r, Color c)
    {
        using var p = new Pen(c, Math.Max(2f, r.Width / 14f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float x = r.X + r.Width * .16f, w = r.Width * .68f, y = r.Y + r.Height * .2f, step = r.Height * .2f;
        for (int i = 0; i < 4; i++) g.DrawLine(p, x, y + i * step, x + (i == 3 ? w * .55f : w), y + i * step);
    }
    public static void GlyphImage(Graphics g, Rectangle r, Color c)
    {
        float w = r.Width * .66f, h = r.Height * .56f, x = r.X + (r.Width - w) / 2, y = r.Y + (r.Height - h) / 2;
        using var p = new Pen(c, Math.Max(2f, r.Width / 16f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var gp = new GraphicsPath(); float d = h * .28f;
        gp.AddArc(x, y, d, d, 180, 90); gp.AddArc(x + w - d, y, d, d, 270, 90); gp.AddArc(x + w - d, y + h - d, d, d, 0, 90); gp.AddArc(x, y + h - d, d, d, 90, 90); gp.CloseFigure();
        g.DrawPath(p, gp);
        g.DrawLines(p, new[] { new PointF(x + w * .12f, y + h * .8f), new PointF(x + w * .42f, y + h * .42f), new PointF(x + w * .62f, y + h * .66f), new PointF(x + w * .74f, y + h * .54f), new PointF(x + w * .9f, y + h * .8f) });
        using var b = new SolidBrush(c); g.FillEllipse(b, x + w * .68f, y + h * .16f, h * .16f, h * .16f);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        int S(int n) => (int)Math.Round(n * DeviceDpi / 96.0);
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.Black);
        using var path = new GraphicsPath(); int d = S(26);
        path.AddArc(1, 1, d, d, 180, 90); path.AddArc(Width - d - 2, 1, d, d, 270, 90); path.AddArc(Width - d - 2, Height - d - 2, d, d, 0, 90); path.AddArc(1, Height - d - 2, d, d, 90, 90); path.CloseFigure();
        Color hot = Light ? Color.FromArgb(248, 233, 198) : Color.FromArgb(42, 39, 32);
        if (Danger) hot = Light ? Color.FromArgb(250, 226, 222) : Color.FromArgb(48, 28, 26);
        using (var fill = new SolidBrush(Ui.Blend(BackColor, hot, t))) g.FillPath(fill, path);
        using var pen = new Pen(Ui.Blend(Color.FromArgb(67, 73, 86), Accent, Math.Max(t, Focused ? 1 : 0)), 1.4f) { DashStyle = DashStyle.Dash, DashOffset = phase };
        g.DrawPath(pen, path);
        if (Picture != null)
        {
            var box = new Rectangle(4, 4, Width - 8, Height - 8); float sc = Math.Min((float)box.Width / Picture.Width, (float)box.Height / Picture.Height);
            int pw = (int)(Picture.Width * sc), ph = (int)(Picture.Height * sc);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(Picture, box.X + (box.Width - pw) / 2, box.Y + (box.Height - ph) / 2, pw, ph);
            if (t > 0) { using var veil = new SolidBrush(Color.FromArgb((int)(120 * t), Color.Black)); g.FillRectangle(veil, box); }
            return;
        }
        if (Compact)
        {
            var cf = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix; if (Arabic) cf |= TextFormatFlags.RightToLeft;
            int gw = S(26); var gr2 = new Rectangle(S(8), (Height - gw) / 2, gw, gw); Glyph?.Invoke(g, gr2, Accent);
            using var f2 = Ui.F(8.5f, FontStyle.Bold);
            TextRenderer.DrawText(g, Headline, f2, new Rectangle(gw + S(14), S(2), Width - gw - S(22), Height - S(4)), Light ? Color.FromArgb(24, 27, 34) : Color.White, cf);
            return;
        }
        int gs = (int)(Height * .30f * (1 + .1f * t)); var gr = new Rectangle((Width - gs) / 2, (int)(Height * .12f), gs, gs);
        Glyph?.Invoke(g, gr, Accent);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        if (Arabic) flags |= TextFormatFlags.RightToLeft;
        using var head = Ui.F(Height > 150 ? 11f : 9f, FontStyle.Bold); using var small = Ui.F(8.5f);
        int ty = (int)(Height * .50f);
        var hr = new Rectangle(S(8), ty, Width - S(16), (int)(Height * .30f));
        TextRenderer.DrawText(g, Headline, head, hr, Light ? Color.FromArgb(24, 27, 34) : Color.White, flags);
        if (Hint.Length > 0) TextRenderer.DrawText(g, Hint, small, new Rectangle(S(8), (int)(Height * .78f), Width - S(16), (int)(Height * .2f)), Light ? Color.FromArgb(89, 95, 108) : Color.FromArgb(170, 179, 194), flags);
    }
}

// One small preview of how the image will look in a fit mode, on a checkerboard so transparency is visible.
public sealed class FitThumb : Control
{
    public Bitmap? Img; public bool Selected, Light; public Color Accent = Color.Gold;
    public FitThumb() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Color.Black);
        var r = new Rectangle(2, 2, Width - 5, Height - 5);
        Color c1 = Light ? Color.FromArgb(236, 238, 242) : Color.FromArgb(30, 32, 38), c2 = Light ? Color.FromArgb(214, 217, 224) : Color.FromArgb(46, 49, 57);
        int s = Math.Max(4, r.Width / 8);
        for (int y = 0; y * s < r.Height; y++) for (int x = 0; x * s < r.Width; x++)
        {
            using var b = new SolidBrush((x + y) % 2 == 0 ? c1 : c2);
            g.FillRectangle(b, r.X + x * s, r.Y + y * s, Math.Min(s, r.Width - x * s), Math.Min(s, r.Height - y * s));
        }
        if (Img != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(Img, r); }
        using var pen = new Pen(Selected ? Accent : (Light ? Color.FromArgb(219, 222, 229) : Color.FromArgb(40, 46, 58)), Selected ? 2.4f : 1f);
        g.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
    }
}

// Window for the icon image of a dropped folder or video: a square to drop an image on, or "from inside the folder".
public sealed class IconSourceDialog : Popup
{
    public string? Result;
    readonly string? insideDir; readonly Label msg; readonly bool video;
    public static string[] ImagesIn(string dir)
    {
        try
        {
            return Directory.EnumerateFiles(dir).Where(f => BatchExport.ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())
                && !Path.GetFileName(f).Equals("folder.ico", StringComparison.OrdinalIgnoreCase)
                && (File.GetAttributes(f) & FileAttributes.ReparsePoint) == 0).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch { return []; }
    }
    public IconSourceDialog(Ui ui, string targetName, string? insideDir, bool video) : base(ui, ui.T("Choose an icon", "اختار أيقونة"), 380, 470)
    {
        this.insideDir = insideDir; this.video = video;
        var l = Lbl(ui.T("Icon for: ", "أيقونة لـ: ") + targetName, 20, 52, 340, 28, ui.Muted); l.AutoEllipsis = true;
        var tile = new DropTile { Light = ui.Light, Arabic = ui.Arabic, Accent = ui.Gold, BackColor = ui.Card, Glyph = DropTile.GlyphImage, AllowDrop = true,
            Headline = ui.T("Drop an image here", "اسحب الصورة هنا"), Hint = ui.T("or click to choose", "أو اضغط للاختيار") };
        Place(tile, 90, 92, 200, 200);
        tile.Click += (_, _) =>
        {
            using var d = new OpenFileDialog { Filter = "Icons & images|*.ico;*.png;*.jpg;*.jpeg;*.webp;*.exe;*.dll", Title = ui.T("Choose icon image", "اختار صورة الأيقونة") };
            if (d.ShowDialog(this) == DialogResult.OK && ImageConverter.IsSupported(d.FileName)) Finish(d.FileName);
        };
        tile.DragEnter += (_, e) => { var p = Paths(e); bool ok = p.Length == 1 && File.Exists(p[0]) && ImageConverter.IsSupported(p[0]); e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None; tile.DragHot = ok; };
        tile.DragLeave += (_, _) => tile.DragHot = false;
        tile.DragDrop += (_, e) => { tile.DragHot = false; var p = Paths(e); BeginInvoke(() => { if (p.Length == 1 && File.Exists(p[0]) && ImageConverter.IsSupported(p[0])) Finish(p[0]); else Note(ui.T("Drop one image file.", "اسحب ملف صورة واحد.")); }); };
        Lbl(ui.T("or", "أو"), 20, 300, 340, 20, ui.Muted).TextAlign = ContentAlignment.MiddleCenter;
        var inside = Btn(video ? ui.T("From the video's folder", "من فولدر الفيديو") : ui.T("From inside the folder", "من جوه الفولدر"), 20, 326, 340, 40, ui.Card, ui.Ink);
        inside.Enabled = insideDir != null; inside.Click += (_, _) => FromInside();
        msg = Lbl("", 20, 372, 340, 22, ui.Light ? Color.FromArgb(165, 50, 40) : Color.FromArgb(241, 163, 153)); msg.TextAlign = ContentAlignment.MiddleCenter;
        var cancel = Btn(ui.T("Cancel", "إلغاء"), 20, 404, 340, 40, ui.Card, ui.Muted);
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
    }
    static string[] Paths(DragEventArgs e) => e.Data?.GetData(DataFormats.FileDrop) as string[] ?? [];
    void Note(string s) => msg.Text = s;
    void Finish(string file) { Result = file; DialogResult = DialogResult.OK; Close(); }
    public void FromInside()
    {
        if (insideDir == null) return;
        var images = ImagesIn(insideDir);
        if (images.Length == 0) { Note(video ? ui.T("No image beside the video. Drop one above.", "مفيش صورة جنب الفيديو. اسحب صورة فوق.") : ui.T("No images in this folder.", "مفيش صور في المجلد ده.")); return; }
        if (images.Length == 1) { Finish(images[0]); return; }
        using var pick = new ImagePickDialog(ui, images);
        if (pick.ShowDialog(this) == DialogResult.OK && pick.Result != null) Finish(pick.Result);
    }
}

// Picker for several images found inside a folder, with small thumbnails.
public sealed class ImagePickDialog : Popup
{
    public string? Result; public readonly ListBox List = new();
    readonly Dictionary<string, Bitmap?> thumbs = new();
    public ImagePickDialog(Ui ui, string[] images) : base(ui, ui.T("Pick an image", "اختار صورة"), 400, 520)
    {
        Lbl(ui.T($"{images.Length} images found. Choose the one to use.", $"لقينا {images.Length} صورة. اختار اللي تحبه."), 20, 52, 360, 28, ui.Muted);
        List.DrawMode = DrawMode.OwnerDrawFixed; List.ItemHeight = 52; List.BorderStyle = BorderStyle.None; List.BackColor = ui.Card; List.ForeColor = ui.Ink; List.IntegralHeight = false;
        List.RightToLeft = ui.Rtl; foreach (var i in images) List.Items.Add(i); List.SelectedIndex = 0;
        List.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return; string f = (string)List.Items[e.Index]; bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? ui.On : ui.Card)) e.Graphics.FillRectangle(b, e.Bounds);
            var th = Thumb(f); int x = ui.Arabic ? e.Bounds.Right - 56 : e.Bounds.X + 8;
            if (th != null) e.Graphics.DrawImage(th, x, e.Bounds.Y + 6, 40, 40);
            var fl = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | (ui.Arabic ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
            var tr = ui.Arabic ? new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 70, e.Bounds.Height) : new Rectangle(e.Bounds.X + 56, e.Bounds.Y, e.Bounds.Width - 64, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, Path.GetFileName(f), Font, tr, sel ? ui.Gold : ui.Ink, fl);
        };
        Place(List, 20, 90, 360, 340);
        var ok = Btn(ui.T("Use this image", "استخدم الصورة دي"), 20, 450, 150, 40, ui.Gold, ui.Light ? Color.White : Color.Black);
        var cancel = Btn(ui.T("Cancel", "إلغاء"), 300, 450, 80, 40, ui.Card, ui.Ink);
        var other = Btn(ui.T("Browse...", "استعراض..."), 180, 450, 110, 40, ui.Card, ui.Ink);
        other.Click += (_, _) => { using var d = new OpenFileDialog { Filter = "Icons & images|*.ico;*.png;*.jpg;*.jpeg;*.webp;*.exe;*.dll", Title = ui.T("Choose icon image", "اختار صورة الأيقونة") }; if (d.ShowDialog(this) == DialogResult.OK && ImageConverter.IsSupported(d.FileName)) { Result = d.FileName; DialogResult = DialogResult.OK; Close(); } };
        ok.Click += (_, _) => Take(); cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        List.DoubleClick += (_, _) => Take(); AcceptButton = ok;
    }
    void Take() { if (List.SelectedItem is string s) { Result = s; DialogResult = DialogResult.OK; Close(); } }
    Bitmap? Thumb(string f)
    {
        if (thumbs.TryGetValue(f, out var b)) return b;
        try { if (new FileInfo(f).Length > 24L * 1024 * 1024) { thumbs[f] = null; return null; } using var src = ImageConverter.LoadForCover(f); b = ImageConverter.Preview(src, 40, ImageFit.Center); }
        catch { b = null; }
        thumbs[f] = b; return b;
    }
    protected override void Dispose(bool disposing) { if (disposing) foreach (var t in thumbs.Values) t?.Dispose(); base.Dispose(disposing); }
}
