using System.Drawing.Drawing2D;

namespace FolderIcon;

sealed class MiniSlider : Control
{
    public int Min, Max, Value; public Color Accent, Track; public event Action? Changed; bool drag;
    public MiniSlider() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true); Cursor = Cursors.Hand; TabStop = true; }
    public void Set(int v) { Value = Math.Clamp(v, Min, Max); Invalidate(); }
    void Pick(int x) { int pad = Height / 2; double t = Math.Clamp((x - pad) / (double)Math.Max(1, Width - 2 * pad), 0, 1); if (RightToLeft == RightToLeft.Yes) t = 1 - t; int v = Min + (int)Math.Round(t * (Max - Min)); if (v != Value) { Value = v; Invalidate(); Changed?.Invoke(); } }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); drag = true; Focus(); Pick(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag) Pick(e.X); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = false; }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); int d = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0; if (RightToLeft == RightToLeft.Yes) d = -d; if (d != 0) { Set(Value + d); Changed?.Invoke(); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.Black);
        int pad = Height / 2; double t = (Value - Min) / (double)Math.Max(1, Max - Min); if (RightToLeft == RightToLeft.Yes) t = 1 - t; float cx = pad + (float)(t * (Width - 2 * pad)), cy = Height / 2f;
        using var tp = new Pen(Track, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawLine(tp, pad, cy, Width - pad, cy);
        using var ap = new Pen(Accent, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawLine(ap, RightToLeft == RightToLeft.Yes ? Width - pad : pad, cy, cx, cy);
        float r = Height * .32f; using var b = new SolidBrush(Accent); g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);
        if (Focused) { using var fp = new Pen(Accent, 1.5f); g.DrawEllipse(fp, cx - r - 3, cy - r - 3, (r + 3) * 2, (r + 3) * 2); }
    }
}

sealed class Swatch : Control
{
    public Color? Fill; public bool Selected; public Color Accent, Edge;
    public Swatch() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.Black);
        var r = new RectangleF(3, 3, Width - 7, Height - 7);
        if (Fill == null) { using var p = new Pen(Edge, 1.6f) { DashStyle = DashStyle.Dash }; g.DrawEllipse(p, r); using var p2 = new Pen(Edge, 1.6f); g.DrawLine(p2, r.Left + 5, r.Bottom - 5, r.Right - 5, r.Top + 5); }
        else { using var b = new SolidBrush(Fill.Value); g.FillEllipse(b, r); using var p = new Pen(Edge, 1f); g.DrawEllipse(p, r); }
        if (Selected) { using var p = new Pen(Accent, 2.2f); g.DrawEllipse(p, 0.5f, 0.5f, Width - 2, Height - 2); }
    }
}

public sealed class StyleDialog : Popup
{
    Bitmap original, work; string? sourceName; ImageFit fit = AppSettings.Fit; readonly FitThumb thumb; readonly Label info;
    readonly List<Control> lookPage = new(), adjPage = new(); readonly List<Action> updaters = new(); readonly List<(ImageFit f, Button b)> fitBtns = new();
    Button tabLook = null!, tabAdj = null!; DropTile tile = null!; bool useDefaultSample = true;
    public StyleDialog(Ui ui, Bitmap sample) : base(ui, ui.T("Icon style", "شكل الأيقونة"), 440, 700)
    {
        original = new Bitmap(sample); work = new Bitmap(original); sourceName = null; AllowDrop = true;
        // drop box
        tile = new DropTile { Light = ui.Light, Accent = ui.Gold, Arabic = ui.Arabic, BackColor = ui.Card, Compact = true, AllowDrop = true, Headline = ui.T("Drop an icon or a picture here", "اسحب أيقونة أو صورة هنا"), Hint = ui.T("or click to choose one", "أو اضغط لاختيارها") };
        tile.Glyph = DropTile.GlyphImage; tile.AccessibleName = "Picture or icon to edit"; Place(tile, 20, 52, 400, 50);
        tile.Click += (_, _) => PickFile();
        foreach (Control c in new Control[] { tile, this }) { c.DragEnter += OnDragEnter; c.DragLeave += (_, _) => tile.DragHot = false; c.DragDrop += OnDragDrop; }
        // preview and actions
        thumb = new FitThumb { Light = ui.Light, Accent = ui.Gold }; Place(thumb, 20, 112, 130, 130);
        info = Lbl("", 162, 112, 258, 40, ui.Muted, 8.5f); info.TextAlign = ui.Arabic ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
        var saveIco = Btn(ui.T("Save as ICO", "حفظ كأيقونة ICO"), 162, 156, 258, 28, ui.Card, ui.Ink); saveIco.Click += (_, _) => SaveAs(true);
        var savePng = Btn(ui.T("Save as PNG picture", "حفظ كصورة PNG"), 162, 188, 258, 28, ui.Card, ui.Ink); savePng.Click += (_, _) => SaveAs(false);
        var reset = Btn(ui.T("Reset all edits", "إرجاع كل التعديلات"), 162, 220, 258, 24, ui.Card, ui.Muted); reset.Font = Ui.F(8f, FontStyle.Bold);
        reset.Click += (_, _) => { IconStyle.Reset(); work.Dispose(); work = new Bitmap(original); syncAll(); Redraw(); };
        // pages
        tabLook = Btn(ui.T("Shape and look", "الشكل"), 20, 254, 196, 30, ui.Gold, ui.Light ? Color.White : Color.Black);
        tabAdj = Btn(ui.T("Adjust the picture", "تعديل الصورة"), 224, 254, 196, 30, ui.Card, ui.Ink);
        tabLook.Click += (_, _) => Page(0); tabAdj.Click += (_, _) => Page(1);
        var sliders = new List<MiniSlider>(); var swB = new List<Swatch>(); var swK = new List<Swatch>(); CheckBox shadow = null!, gloss = null!;
        MiniSlider size = new(), corner = new(), border = new(), bright = new(), contrast = new(), satur = new();
        void Sync()
        {
            size.Set(IconStyle.Scale); corner.Set(IconStyle.Radius); border.Set(IconStyle.Border); bright.Set(IconStyle.Brightness); contrast.Set(IconStyle.Contrast); satur.Set(IconStyle.Saturation);
            foreach (var u in updaters) u();
            foreach (var s in swB) { s.Selected = s.Fill != null && IconStyle.BorderColor.ToArgb() == s.Fill.Value.ToArgb(); s.Invalidate(); }
            foreach (var s in swK) { s.Selected = (s.Fill == null && IconStyle.Back == null) || (s.Fill != null && IconStyle.Back != null && s.Fill.Value.ToArgb() == IconStyle.Back.Value.ToArgb()); s.Invalidate(); }
            shadow.Checked = IconStyle.Shadow; gloss.Checked = IconStyle.Gloss;
            foreach (var (f, b) in fitBtns) { bool on = f == fit; b.BackColor = on ? ui.Gold : ui.Card; b.ForeColor = on ? (ui.Light ? Color.White : Color.Black) : ui.Ink; }
        }
        syncAll = Sync;
        List<Control> Track(List<Control> page, Action build) { int n = Controls.Count; build(); for (int i = n; i < Controls.Count; i++) page.Add(Controls[i]); return page; }
        const int Y0 = 296;
        Track(lookPage, () =>
        {
            Lbl(ui.T("Templates", "قوالب جاهزة"), 20, Y0, 200, 22, ui.Muted, 8.5f);
            var names = new[] { ("none", ui.T("None", "بدون")), ("circle", ui.T("Circle", "دائرة")), ("rounded", ui.T("Rounded", "مستدير")), ("shadow", ui.T("Shadow", "ظل")), ("gloss", ui.T("Gloss", "لمعة")) };
            for (int i = 0; i < names.Length; i++)
            {
                string key = names[i].Item1; var b = Btn(names[i].Item2, 20 + i * 80, Y0 + 24, 74, 30, ui.Card, ui.Ink);
                b.Click += (_, _) => { IconStyle.Template(key); Sync(); Redraw(); };
            }
            Row(ui.T("Size", "الحجم"), size, Y0 + 66, 40, 100, () => IconStyle.Scale, v => IconStyle.Scale = v, "%");
            Row(ui.T("Corners", "الزوايا"), corner, Y0 + 100, 0, 50, () => IconStyle.Radius, v => IconStyle.Radius = v, "%");
            Row(ui.T("Border", "الإطار"), border, Y0 + 134, 0, 12, () => IconStyle.Border, v => IconStyle.Border = v, "%");
            var cols = new Color[] { Color.White, Color.Black, Color.FromArgb(235, 192, 102), Color.FromArgb(220, 60, 60), Color.FromArgb(60, 130, 230), Color.FromArgb(60, 190, 120), Color.FromArgb(150, 90, 220) };
            Lbl(ui.T("Border color", "لون الإطار"), 20, Y0 + 172, 110, 28);
            for (int i = 0; i < cols.Length; i++) { var sw = new Swatch { Fill = cols[i], Accent = ui.Gold, Edge = ui.Muted }; Place(sw, 134 + i * 36, Y0 + 172, 30, 28); var c = cols[i]; sw.Click += (_, _) => { IconStyle.BorderColor = c; if (IconStyle.Border == 0) IconStyle.Border = 4; Sync(); Redraw(); }; swB.Add(sw); }
            Lbl(ui.T("Background", "الخلفية"), 20, Y0 + 206, 110, 28);
            var none = new Swatch { Fill = null, Accent = ui.Gold, Edge = ui.Muted }; Place(none, 134, Y0 + 206, 30, 28); none.Click += (_, _) => { IconStyle.Back = null; Sync(); Redraw(); }; swK.Add(none);
            for (int i = 0; i < cols.Length; i++) { var sw = new Swatch { Fill = cols[i], Accent = ui.Gold, Edge = ui.Muted }; Place(sw, 134 + (i + 1) * 36, Y0 + 206, 30, 28); var c = cols[i]; sw.Click += (_, _) => { IconStyle.Back = c; Sync(); Redraw(); }; swK.Add(sw); }
            shadow = new CheckBox { Text = ui.T("Soft shadow", "ظل ناعم"), ForeColor = ui.Ink, Cursor = Cursors.Hand, AutoSize = false }; Place(shadow, 20, Y0 + 244, 190, 26);
            gloss = new CheckBox { Text = ui.T("Gloss", "لمعة"), ForeColor = ui.Ink, Cursor = Cursors.Hand, AutoSize = false }; Place(gloss, 220, Y0 + 244, 180, 26);
            shadow.CheckedChanged += (_, _) => { if (IconStyle.Shadow != shadow.Checked) { IconStyle.Shadow = shadow.Checked; Redraw(); } };
            gloss.CheckedChanged += (_, _) => { if (IconStyle.Gloss != gloss.Checked) { IconStyle.Gloss = gloss.Checked; Redraw(); } };
        });
        Track(adjPage, () =>
        {
            Lbl(ui.T("If the picture is not square", "لو الصورة مش مربعة"), 20, Y0, 400, 22, ui.Muted, 8.5f);
            var fe = new Dictionary<ImageFit, string> { [ImageFit.Center] = ui.T("Center", "توسيط"), [ImageFit.Stretch] = ui.T("Stretch", "تمديد"), [ImageFit.Circle] = ui.T("Circle", "دائري"), [ImageFit.Crop] = ui.T("Crop", "قص"), [ImageFit.Auto] = ui.T("Auto", "تلقائي"), [ImageFit.AsIs] = ui.T("As is", "كما هي") };
            for (int i = 0; i < ImageConverter.Order.Length; i++)
            {
                var f = ImageConverter.Order[i]; var b = Btn(fe[f], 20 + i * 67, Y0 + 24, 63, 28, ui.Card, ui.Ink); b.Font = Ui.F(8f, FontStyle.Bold); fitBtns.Add((f, b));
                b.Click += (_, _) => { fit = f; AppSettings.Fit = f; Sync(); Redraw(); };
            }
            Row(ui.T("Brightness", "السطوع"), bright, Y0 + 66, -50, 50, () => IconStyle.Brightness, v => IconStyle.Brightness = v, "");
            Row(ui.T("Contrast", "التباين"), contrast, Y0 + 100, -50, 50, () => IconStyle.Contrast, v => IconStyle.Contrast = v, "");
            Row(ui.T("Color", "الألوان"), satur, Y0 + 134, -100, 100, () => IconStyle.Saturation, v => IconStyle.Saturation = v, "");
            var bw = Btn(ui.T("Black and white", "أبيض وأسود"), 20, Y0 + 176, 196, 28, ui.Card, ui.Ink); bw.Click += (_, _) => { IconStyle.Saturation = -100; Sync(); Redraw(); };
            var rl = Btn(ui.T("Rotate left", "لف يسار"), 224, Y0 + 176, 196, 28, ui.Card, ui.Ink); rl.Click += (_, _) => Edit(RotateFlipType.Rotate270FlipNone);
            var rr = Btn(ui.T("Rotate right", "لف يمين"), 20, Y0 + 210, 196, 28, ui.Card, ui.Ink); rr.Click += (_, _) => Edit(RotateFlipType.Rotate90FlipNone);
            var fh = Btn(ui.T("Flip left-right", "اقلب يمين يسار"), 224, Y0 + 210, 196, 28, ui.Card, ui.Ink); fh.Click += (_, _) => Edit(RotateFlipType.RotateNoneFlipX);
            var fv = Btn(ui.T("Flip up-down", "اقلب فوق تحت"), 20, Y0 + 244, 196, 28, ui.Card, ui.Ink); fv.Click += (_, _) => Edit(RotateFlipType.RotateNoneFlipY);
            var rs = Btn(ui.T("Original picture", "الصورة الأصلية"), 224, Y0 + 244, 196, 28, ui.Card, ui.Ink); rs.Click += (_, _) => { work.Dispose(); work = new Bitmap(original); Redraw(); };
        });
        Lbl(ui.T("Style applies to every icon made from a picture (not to ready .ico, EXE or DLL icons) and is remembered. Rotate and flip only change the picture here.", "الشكل بيتطبق على كل أيقونة معمولة من صورة (مش على ملفات ico أو EXE أو DLL الجاهزة) وبيتحفظ. اللف والقلب بيغيّروا الصورة هنا بس."), 20, 584, 400, 52, ui.Muted, 8f).TextAlign = ui.Arabic ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
        var done = Btn(ui.T("Done", "تم"), 20, 650, 400, 34, ui.Gold, ui.Light ? Color.White : Color.Black); done.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        void Row(string label, MiniSlider sl, int y, int min, int max, Func<int> read, Action<int> write, string unit)
        {
            Lbl(label, 20, y, 100, 28); sl.Min = min; sl.Max = max; sl.Accent = ui.Gold; sl.Track = ui.Edge; sl.RightToLeft = ui.Rtl; Place(sl, 124, y, 220, 28);
            var v = Lbl("", 352, y, 48, 28, ui.Muted); v.TextAlign = ContentAlignment.MiddleRight; v.RightToLeft = RightToLeft.No;
            sl.Changed += () => { write(sl.Value); v.Text = sl.Value + unit; Redraw(); }; updaters.Add(() => v.Text = read() + unit);
        }
        Page(0); Sync(); Redraw(); Describe();
        FormClosed += (_, _) => { thumb.Img?.Dispose(); original.Dispose(); work.Dispose(); };
    }
    Action syncAll = () => { };
    void Page(int p)
    {
        foreach (var c in lookPage) c.Visible = p == 0; foreach (var c in adjPage) c.Visible = p == 1;
        bool dark = ui.Light; tabLook.BackColor = p == 0 ? ui.Gold : ui.Card; tabLook.ForeColor = p == 0 ? (dark ? Color.White : Color.Black) : ui.Ink;
        tabAdj.BackColor = p == 1 ? ui.Gold : ui.Card; tabAdj.ForeColor = p == 1 ? (dark ? Color.White : Color.Black) : ui.Ink;
    }
    void Redraw()
    {
        var old = thumb.Img; thumb.Img = ImageConverter.Preview(work, 128, fit); old?.Dispose(); thumb.Invalidate(); AppSettings.Save();
    }
    void Describe()
    {
        info.Text = useDefaultSample ? ui.T("Drop a picture or an icon to start editing it. Until then the icona logo is shown.", "اسحب صورة أو أيقونة وابدأ تعدّل عليها. لحد كده بيظهر لوجو icona.") : (sourceName ?? "") + "\r\n" + original.Width + " x " + original.Height + " px";
    }
    void Edit(RotateFlipType t) { work.RotateFlip(t); Redraw(); }
    void OnDragEnter(object? s, DragEventArgs e) { bool ok = (e.Data?.GetData(DataFormats.FileDrop) as string[])?.Length == 1 && File.Exists(((string[])e.Data!.GetData(DataFormats.FileDrop)!)[0]) && ImageConverter.IsSupported(((string[])e.Data!.GetData(DataFormats.FileDrop)!)[0]); e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None; tile.DragHot = ok; }
    void OnDragDrop(object? s, DragEventArgs e) { tile.DragHot = false; if (e.Data?.GetData(DataFormats.FileDrop) is string[] p && p.Length > 0) BeginInvoke(() => Load(p[0])); }
    void PickFile()
    {
        using var d = new OpenFileDialog { Title = ui.T("Choose a picture or an icon", "اختار صورة أو أيقونة"), Filter = ui.T("Pictures and icons", "صور وأيقونات") + "|*.png;*.jpg;*.jpeg;*.webp;*.ico;*.exe;*.dll" };
        if (d.ShowDialog(this) == DialogResult.OK) Load(d.FileName);
    }
    public void Load(string path)
    {
        try
        {
            var bmp = ImageConverter.LoadForEdit(path); original.Dispose(); work.Dispose(); original = bmp; work = new Bitmap(bmp);
            sourceName = Path.GetFileName(path); useDefaultSample = false; Describe(); Redraw();
        }
        catch (Exception ex) { MsgBox.Show(this, ui.T("Could not open this file: ", "مقدرتش أفتح الملف ده: ") + ex.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    void SaveAs(bool ico)
    {
        try
        {
            string stem = sourceName != null ? Path.GetFileNameWithoutExtension(sourceName) : "icon";
            using var d = new SaveFileDialog { Filter = ico ? "ICO|*.ico" : "PNG|*.png", FileName = stem + (ico ? ".ico" : "-edited.png"), Title = ui.T("Save", "حفظ") };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            if (ico) File.WriteAllBytes(d.FileName, ImageConverter.FromBitmap(work, fit));
            else { using var bmp = ImageConverter.Preview(work, 512, fit); bmp.Save(d.FileName, System.Drawing.Imaging.ImageFormat.Png); }
            MsgBox.Show(this, ui.T("Saved: ", "اتحفظ: ") + d.FileName, "icona", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MsgBox.Show(this, ui.T("Could not save: ", "مقدرتش أحفظ: ") + ex.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    // test hooks
    public void TestPage(int p) => Page(p);
    public void TestFit(ImageFit f) { fit = f; syncAll(); Redraw(); }
    public void TestEdit(RotateFlipType t) => Edit(t);
}
