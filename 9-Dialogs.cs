using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace FolderIcon;


// Optional user-chosen UI font. Anything wrong with the file means the normal font is used instead.
public static class Fonts
{
    public static string? Path; public static string DisplayName = "Segoe UI";
    static FontFamily? family; static PrivateFontCollection? pfc;
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResourceExW(string file, uint flags, IntPtr reserved);
    public static bool TryLoad(string file, out FontFamily? fam, out string error)
    {
        fam = null; error = "";
        try
        {
            if (!System.IO.File.Exists(file)) { error = "File not found."; return false; }
            string ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
            if (ext is not (".ttf" or ".otf" or ".ttc")) { error = "Choose a .ttf or .otf font file."; return false; }
            if (new FileInfo(file).Length > 40L * 1024 * 1024) { error = "Font file is too large."; return false; }
            var c = new PrivateFontCollection(); c.AddFontFile(file);
            if (c.Families.Length == 0) { c.Dispose(); error = "This file has no usable font."; return false; }
            if (OperatingSystem.IsWindows() && AddFontResourceExW(file, 0x10, IntPtr.Zero) <= 0) { c.Dispose(); error = "Windows could not load this font."; return false; }
            var f = c.Families[0];
            using (var test = new Font(f, 10f, f.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold))
            {
                var m = TextRenderer.MeasureText("Aa", test);
                if (m.Width <= 0 || m.Height <= 0) { c.Dispose(); error = "This font could not draw text."; return false; }
            }
            pfc?.Dispose(); pfc = c; fam = f; return true;
        }
        catch (Exception e) { error = e.Message; return false; }
    }
    // file == null: back to the default font. Returns an error text, or null when it worked.
    public static string? Apply(string? file)
    {
        if (file == null) { Path = null; family = null; DisplayName = "Segoe UI"; return null; }
        if (!TryLoad(file, out var f, out var err)) return err;
        Path = file; family = f; DisplayName = f!.Name; return null;
    }
    public static Font Make(float size, FontStyle style = FontStyle.Regular)
    {
        try
        {
            if (family != null)
            {
                var st = family.IsStyleAvailable(style) ? style : (family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : style);
                return new Font(family, size, st);
            }
        }
        catch { }
        return new Font("Segoe UI", size, style);
    }
}

public sealed class Ui
{
    public static Font F(float size, FontStyle style = FontStyle.Regular) => Fonts.Make(size, style);
    public static bool Animate = true;
    public static bool ForceAnim;
    public static bool Anim => Animate && (ForceAnim || SystemInformation.IsMenuAnimationEnabled);
    public static Color Blend(Color a, Color b, double p) => Color.FromArgb((int)(a.R + (b.R - a.R) * p), (int)(a.G + (b.G - a.G) * p), (int)(a.B + (b.B - a.B) * p));
    public bool Light, Arabic;
    public Color Bg => Light ? Color.White : Color.Black;
    public Color Card => Light ? Color.FromArgb(243, 244, 247) : Color.FromArgb(18, 20, 25);
    public Color Muted => Light ? Color.FromArgb(89, 95, 108) : Color.FromArgb(157, 167, 186);
    public Color Gold => Light ? Color.FromArgb(130, 86, 12) : Color.FromArgb(235, 192, 102);
    public Color Ink => Light ? Color.FromArgb(24, 27, 34) : Color.White;
    public Color Edge => Light ? Color.FromArgb(219, 222, 229) : Color.FromArgb(40, 46, 58);
    public Color On => Light ? Color.FromArgb(248, 233, 198) : Color.FromArgb(65, 55, 36);
    public RightToLeft Rtl => Arabic ? RightToLeft.Yes : RightToLeft.No;
    public string T(string en, string ar) => Arabic ? ar : en;

    public static void Round(Control control, int radius)
    {
        if (control.Width < 1 || control.Height < 1) return;
        using var gp = new GraphicsPath(); int d = radius * 2;
        gp.AddArc(0, 0, d, d, 180, 90); gp.AddArc(control.Width - d - 1, 0, d, d, 270, 90);
        gp.AddArc(control.Width - d - 1, control.Height - d - 1, d, d, 0, 90); gp.AddArc(0, control.Height - d - 1, d, d, 90, 90);
        gp.CloseFigure(); var old = control.Region; control.Region = new Region(gp); old?.Dispose();
    }
}

// Small themed, rounded, borderless window used for settings, contact, explanation and confirmation.
public class Popup : Form
{
    protected readonly Ui ui; protected readonly int W, H;
    readonly Label head = new(); readonly GlyphButton closeBtn = new();
    public Popup(Ui ui, string title, int w, int h)
    {
        this.ui = ui; W = w; H = h;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; ShowIcon = false;
        ClientSize = new Size(w, h); BackColor = ui.Bg; ForeColor = ui.Ink; Font = Ui.F(9); DoubleBuffered = true;
        RightToLeft = ui.Rtl;
        head.Text = title; head.Font = Ui.F(13, FontStyle.Bold); head.ForeColor = ui.Ink; head.TextAlign = ContentAlignment.MiddleLeft;
        Place(head, 20, 14, w - 80, 32);
        closeBtn.Glyph = MainForm.DrawClose; closeBtn.FlatStyle = FlatStyle.Flat; closeBtn.FlatAppearance.BorderSize = 0;
        closeBtn.BackColor = ui.Bg; closeBtn.ForeColor = ui.Ink; closeBtn.Cursor = Cursors.Hand; closeBtn.AccessibleName = "Close";
        closeBtn.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Place(closeBtn, w - 20 - 28, 14, 28, 32);
        MouseDown += Drag; head.MouseDown += Drag;
    }
    protected void Place(Control c, int x, int y, int w, int h) { c.SetBounds(ui.Arabic ? W - x - w : x, y, w, h); Controls.Add(c); }
    protected Button Btn(string text, int x, int y, int w, int h, Color back, Color fore)
    {
        var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Cursor = Cursors.Hand, UseVisualStyleBackColor = false, Font = Ui.F(9, FontStyle.Bold) };
        b.FlatAppearance.BorderSize = 0; b.Resize += (_, _) => Ui.Round(b, 9);
        Place(b, x, y, w, h); Ui.Round(b, 9); return b;
    }
    protected Label Lbl(string text, int x, int y, int w, int h, Color? color = null, float size = 9, bool bold = false)
    {
        var l = new Label { Text = text, ForeColor = color ?? ui.Ink, Font = Ui.F(size, bold ? FontStyle.Bold : FontStyle.Regular), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = false };
        Place(l, x, y, w, h); return l;
    }
    protected void Divider(int y) { var p = new Panel { BackColor = ui.Edge }; Place(p, 20, y, W - 40, 1); }
    void Drag(object? s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Ui.Round(this, Math.Max(8, (int)(16 * DeviceDpi / 96.0))); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Ui.Round(this, Math.Max(8, (int)(16 * DeviceDpi / 96.0))); }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(ui.Edge, 2f); e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (k == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
        return base.ProcessCmdKey(ref m, k);
    }
}

static class Native
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
}

public sealed record ConfirmResult(string? Location, bool Invisible, string? Name, ImageFit Fit);

public sealed class ConfirmDialog : Popup
{
    readonly string[] files; readonly TextBox loc = new(), name = new(); readonly CheckBox invis = new();
    readonly RadioButton[] fits = { new(), new(), new(), new(), new(), new() }; public readonly FitThumb[] thumbs = { new(), new(), new(), new(), new(), new() };
    AutoChoice? autoChoice;
    readonly Label summary = new(); readonly string? singleDir;
    public ConfirmResult? Result;
    public static string? CommonDir(IEnumerable<string> files)
    {
        var dirs = files.Select(f => Path.GetDirectoryName(Path.GetFullPath(f)) ?? "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return dirs.Count == 1 ? dirs[0] : null;
    }
    public ConfirmDialog(Ui ui, string[] files, string? overrideLocation, bool invisible, ImageFit fit)
        : base(ui, ui.T("Confirm", "تأكيد"), 440, 600)
    {
        this.files = files; singleDir = CommonDir(files);
        Lbl(ui.T($"{files.Length} icon(s) ready. Check the details, change anything you want, then confirm.", $"{files.Length} أيقونة جاهزة. راجع التفاصيل وعدّل اللي تحبه وبعدين أكّد."), 20, 52, 400, 40, ui.Muted);
        Lbl(ui.T("Location", "المكان"), 20, 98, 400, 20, ui.Muted);
        loc.BorderStyle = BorderStyle.FixedSingle; loc.BackColor = ui.Card; loc.ForeColor = ui.Ink; loc.Text = overrideLocation ?? singleDir ?? "";
        loc.PlaceholderText = ui.T("(next to each icon file)", "(جنب كل ملف أيقونة)"); loc.RightToLeft = RightToLeft.No;
        Place(loc, 20, 120, 296, 28);
        var browse = Btn(ui.T("Browse", "استعراض"), 324, 119, 96, 30, ui.Card, ui.Ink);
        browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { Description = ui.T("New folders location", "مكان إنشاء المجلدات"), UseDescriptionForTitle = true, InitialDirectory = Directory.Exists(loc.Text) ? loc.Text : "" };
            if (d.ShowDialog(this) == DialogResult.OK) { loc.Text = d.SelectedPath; Refresh2(); }
        };
        loc.TextChanged += (_, _) => Refresh2();
        Lbl(ui.T("Folder name", "اسم الفولدر"), 20, 160, 400, 20, ui.Muted);
        invis.Text = ui.T("Invisible name (no name)", "اسم غير مرئي (بدون اسم)"); invis.Checked = invisible; invis.ForeColor = ui.Ink; invis.Cursor = Cursors.Hand; invis.AutoSize = false;
        Place(invis, 20, 182, 400, 26);
        name.BorderStyle = BorderStyle.FixedSingle; name.BackColor = ui.Card; name.ForeColor = ui.Ink; name.MaxLength = 120;
        name.Text = files.Length == 1 ? Path.GetFileNameWithoutExtension(files[0]) : ""; name.PlaceholderText = files.Length == 1 ? "" : ui.T("(each folder is named after its icon file)", "(كل فولدر باسم ملف الأيقونة بتاعه)");
        name.RightToLeft = ui.Rtl; Place(name, 20, 212, 400, 28);
        invis.CheckedChanged += (_, _) => { name.Enabled = !invis.Checked && files.Length == 1; Refresh2(); };
        name.Enabled = !invisible && files.Length == 1; name.TextChanged += (_, _) => Refresh2();
        Lbl(ui.T("If the image is not square", "لو الصورة مش مربعة"), 20, 252, 400, 20, ui.Muted);
        string[] fe = { "Center", "Stretch", "Circle", "Crop", "Auto", "As is" }, fa = { "توسيط", "تمديد", "دائرة", "قص", "تلقائي", "كما هي" };
        for (int i = 0; i < 6; i++)
        {
            fits[i].Text = ui.T(fe[i], fa[i]); fits[i].ForeColor = ui.Ink; fits[i].Cursor = Cursors.Hand; fits[i].AutoSize = false;
            fits[i].Checked = (int)fit == i; Place(fits[i], 20 + i * 67, 274, 67, 26);
            fits[i].CheckedChanged += (_, _) => Refresh2();
            int k = i; thumbs[i].Light = ui.Light; thumbs[i].Accent = ui.Gold; thumbs[i].BackColor = ui.Bg; Place(thumbs[i], 20 + i * 67 + 2, 304, 63, 63);
            thumbs[i].Click += (_, _) => fits[k].Checked = true;
        }
        try
        {
            using var src = ImageConverter.LoadForCover(files[0]);
            for (int i = 0; i < 6; i++) thumbs[i].Img = ImageConverter.Preview(src, 64, (ImageFit)i);
            autoChoice = AutoFit.Choose(src);
        }
        catch { foreach (var th in thumbs) th.Visible = false; }
        Divider(378);
        summary.ForeColor = ui.Ink; summary.TextAlign = ContentAlignment.TopLeft; summary.BackColor = ui.Card; summary.Padding = new Padding(10, 8, 10, 8);
        Place(summary, 20, 392, 400, 140);
        var ok = Btn(ui.T("Confirm", "تأكيد"), 20, 546, 190, 40, ui.Gold, ui.Light ? Color.White : Color.Black);
        var cancel = Btn(ui.T("Cancel", "إلغاء"), 230, 546, 190, 40, ui.Card, ui.Ink);
        ok.Click += (_, _) => Accept(); cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        AcceptButton = ok; Refresh2();
        if (ui.Arabic) foreach (var c in new Control[] { summary }) c.RightToLeft = RightToLeft.Yes;
    }
    ImageFit CurrentFit() { for (int i = 0; i < 6; i++) if (fits[i].Checked) return (ImageFit)i; return ImageFit.Stretch; }
    string FitName(ImageFit f) => f switch
    {
        ImageFit.Auto => AutoName(),
        ImageFit.Center => ui.T("centered, nothing cut", "متوسطة من غير قص"),
        ImageFit.Crop => ui.T("cropped to a square", "مقصوصة لمربع"),
        ImageFit.Circle => ui.T("cropped to a circle, corners transparent", "مقصوصة على شكل دائرة والأركان شفافة"),
        ImageFit.AsIs => ui.T("as is: no stretch, no crop, no enlarging", "زي ما هي: من غير تمديد ولا قص ولا تكبير"),
        _ => ui.T("stretched to fill the square", "ممدودة تملا المربع")
    };
    string AutoName()
    {
        if (autoChoice == null) return ui.T("automatic: the best mode is chosen for each image", "تلقائي: البرنامج يختار أنسب وضع لكل صورة");
        string chosen = FitName(autoChoice.Fit), why = ui.T(autoChoice.En, autoChoice.Ar);
        string head = ui.T("automatic: ", "تلقائي: ") + chosen + " (" + why + ")";
        return files.Length > 1 ? head + ui.T("; shown for the first image, each image is judged separately", "؛ ده للصورة الأولى، وكل صورة بتتحلل لوحدها") : head;
    }
    void Refresh2()
    {
        string where = loc.Text.Trim().Length > 0 ? loc.Text.Trim() : ui.T("next to each icon file", "جنب كل ملف أيقونة");
        string nm = invis.Checked ? ui.T("invisible (blank)", "غير مرئي (فاضي)") : files.Length == 1 && name.Text.Trim().Length > 0 ? "\"" + name.Text.Trim() + "\"" : ui.T("same as the icon file name", "نفس اسم ملف الأيقونة");
        summary.Text = ui.T(
            $"What will happen:\r\n• {files.Length} new folder(s) in: {where}\r\n• Folder name: {nm}\r\n• Icon: {FitName(CurrentFit())}\r\n• The icon is saved inside each folder (folder.ico), so it stays with the folder wherever you move it.\r\n• Your original image files are not changed.",
            $"اللي هيحصل:\r\n• {files.Length} فولدر جديد في: {where}\r\n• اسم الفولدر: {nm}\r\n• الأيقونة: {FitName(CurrentFit())}\r\n• الأيقونة بتتحفظ جوه كل فولدر (folder.ico) فبتفضل معاه مهما نقلته.\r\n• ملفات الصور الأصلية مش بتتغير.");
    }
    void Accept()
    {
        string l = loc.Text.Trim();
        if (l.Length > 0 && !Directory.Exists(l)) { MsgBox.Show(this, ui.T("This location does not exist.", "المكان ده مش موجود."), "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (!invis.Checked && files.Length == 1 && name.Text.Trim().Length == 0) { MsgBox.Show(this, ui.T("Type a folder name, or tick Invisible name.", "اكتب اسم للفولدر أو فعّل الاسم غير المرئي."), "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        Result = new ConfirmResult(l.Length == 0 ? null : l, invis.Checked, !invis.Checked && files.Length == 1 ? name.Text.Trim() : null, CurrentFit());
        DialogResult = DialogResult.OK; Close();
    }
}

public enum SettingsOutcome { None, Restyle, Update }

public sealed class SettingsDialog : Popup
{
    public SettingsOutcome Outcome = SettingsOutcome.None; public bool NewLight, NewArabic;
    readonly Label msg = new(); readonly Button check, upd;
    public SettingsDialog(Ui ui, bool menuOn, Func<bool, string?> setMenu, Func<Task<string>> checkUpdates, Func<string?> newVersion, string version, Func<string?, string?>? setFont = null)
        : base(ui, ui.T("Settings", "الإعدادات"), 420, 580)
    {
        NewLight = ui.Light; NewArabic = ui.Arabic;
        Color sel = ui.Gold, selFore = ui.Light ? Color.White : Color.Black;
        Lbl(ui.T("Theme", "المظهر"), 20, 62, 120, 32);
        var dark = Btn(ui.T("AMOLED black", "أسود"), 150, 62, 125, 32, ui.Light ? ui.Card : sel, ui.Light ? ui.Ink : selFore);
        var white = Btn(ui.T("White", "أبيض"), 285, 62, 115, 32, ui.Light ? sel : ui.Card, ui.Light ? selFore : ui.Ink);
        dark.Click += (_, _) => { if (ui.Light) { NewLight = false; Outcome = SettingsOutcome.Restyle; DialogResult = DialogResult.Retry; Close(); } };
        white.Click += (_, _) => { if (!ui.Light) { NewLight = true; Outcome = SettingsOutcome.Restyle; DialogResult = DialogResult.Retry; Close(); } };
        Lbl(ui.T("Language", "اللغة"), 20, 106, 120, 32);
        var en = Btn("English", 150, 106, 125, 32, ui.Arabic ? ui.Card : sel, ui.Arabic ? ui.Ink : selFore);
        var ar = Btn("العربية", 285, 106, 115, 32, ui.Arabic ? sel : ui.Card, ui.Arabic ? selFore : ui.Ink);
        en.Click += (_, _) => { if (ui.Arabic) { NewArabic = false; Outcome = SettingsOutcome.Restyle; DialogResult = DialogResult.Retry; Close(); } };
        ar.Click += (_, _) => { if (!ui.Arabic) { NewArabic = true; Outcome = SettingsOutcome.Restyle; DialogResult = DialogResult.Retry; Close(); } };
        Lbl(ui.T("Font", "الخط"), 20, 150, 120, 32);
        bool custom = Fonts.Path != null;
        var fontBtn = Btn(custom ? Fonts.DisplayName : ui.T("Choose font file", "اختيار ملف خط"), 150, 150, 140, 32, custom ? sel : ui.Card, custom ? selFore : ui.Ink);
        fontBtn.AutoEllipsis = true;
        var fontDef = Btn(ui.T("Default", "الافتراضي"), 298, 150, 102, 32, ui.Card, ui.Ink);
        fontDef.Enabled = custom;
        if (setFont == null) { fontBtn.Enabled = false; fontDef.Enabled = false; }
        fontBtn.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Fonts|*.ttf;*.otf;*.ttc", Title = ui.T("Choose a font file", "اختار ملف الخط") };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            string? err = setFont!(dlg.FileName);
            if (err != null) { MsgBox.Show(this, ui.T("This font cannot be used: ", "الخط ده مينفعش: ") + err + "\r\n" + ui.T("The current font was kept.", "فضل الخط الحالي."), "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Outcome = SettingsOutcome.Restyle; DialogResult = DialogResult.Retry; Close();
        };
        fontDef.Click += (_, _) => { setFont!(null); Outcome = SettingsOutcome.Restyle; DialogResult = DialogResult.Retry; Close(); };
        Divider(196);
        var menu = new CheckBox { Text = ui.T("Add \"icona\" to the right-click menu (folders, videos)", "إضافة \"icona\" لقائمة الكليك يمين (فولدرات وفيديو)"), Checked = menuOn, ForeColor = ui.Ink, Cursor = Cursors.Hand, AutoSize = false };
        Place(menu, 20, 208, 380, 26);
        bool reverting = false;
        menu.CheckedChanged += (_, _) =>
        {
            if (reverting) return;
            string? err = setMenu(menu.Checked);
            if (err != null) { reverting = true; menu.Checked = !menu.Checked; reverting = false; MsgBox.Show(this, err, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        var inv = new CheckBox { Text = ui.T("Invisible name for new folders (default)", "اسم غير مرئي للفولدرات الجديدة (الافتراضي)"), Checked = AppSettings.Invisible, ForeColor = ui.Ink, Cursor = Cursors.Hand, AutoSize = false };
        Place(inv, 20, 242, 380, 26);
        inv.CheckedChanged += (_, _) => { AppSettings.Invisible = inv.Checked; AppSettings.Save(); };
        Color red = ui.Light ? Color.FromArgb(165, 50, 40) : Color.FromArgb(241, 120, 108);
        var perm = new CheckBox { Text = ui.T("Permanently delete icon", "مسح نهائي للأيقونة"), Checked = AppSettings.PermanentDelete, ForeColor = red, Font = Ui.F(9, FontStyle.Bold), Cursor = Cursors.Hand, AutoSize = false };
        Place(perm, 20, 276, 380, 26);
        var permNote = Lbl(ui.T("Reset then deletes folder.ico for good: no Recycle Bin, no picture kept.", "الريسيت هيمسح folder.ico نهائيا: من غير سلة ومن غير صورة محفوظة."), 44, 302, 356, 20, ui.Muted, 8.5f);
        bool permRevert = false;
        perm.CheckedChanged += (_, _) =>
        {
            if (permRevert) return;
            if (perm.Checked && MsgBox.Show(this, ui.T("Reset will delete folder.ico permanently. It will not go to the Recycle Bin and no picture of the icon is kept. Turn this on?", "الريسيت هيمسح folder.ico نهائيا. مش هيروح سلة المحذوفات ومفيش صورة هتتحفظ من الأيقونة. تشغّل ده؟"), ui.T("Permanently delete icon", "مسح نهائي للأيقونة"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, true) != DialogResult.Yes)
            { permRevert = true; perm.Checked = false; permRevert = false; return; }
            AppSettings.PermanentDelete = perm.Checked; AppSettings.Save();
        };
        Divider(332);
        check = Btn(ui.T("Check for updates", "التحقق من التحديثات"), 20, 346, 200, 34, ui.Card, ui.Ink);
        var ver = Lbl("icona " + version, 230, 346, 170, 34, ui.Muted); ver.TextAlign = ui.Arabic ? ContentAlignment.MiddleLeft : ContentAlignment.MiddleRight; ver.RightToLeft = RightToLeft.No;
        msg.ForeColor = ui.Muted; msg.TextAlign = ContentAlignment.TopLeft; Place(msg, 20, 388, 380, 42);
        upd = Btn("", 20, 434, 380, 34, ui.Gold, selFore); upd.Visible = false;
        upd.Click += (_, _) => { Outcome = SettingsOutcome.Update; DialogResult = DialogResult.OK; Close(); };
        void ShowUpd() { string? v = newVersion(); if (v != null) { upd.Text = ui.T("Update to v" + v, "تحديث إلى v" + v); upd.Visible = true; } }
        ShowUpd();
        check.Click += async (_, _) =>
        {
            check.Enabled = false; msg.Text = ui.T("Checking for updates...", "جاري التحقق من التحديثات...");
            string r = await checkUpdates(); if (IsDisposed) return;
            msg.Text = r; ShowUpd(); check.Enabled = true;
        };
        var explain = Btn(ui.T("What does each setting do?", "إيه وظيفة كل إعداد؟"), 20, 520, 380, 40, ui.Card, ui.Gold);
        explain.Click += (_, _) => { using var d = new ExplainDialog(ui); d.ShowDialog(this); };
    }
}

public sealed class ExplainDialog : Popup
{
    public static (string title, string text)[] Items(Ui ui) => new[]
    {
        (ui.T("Theme", "المظهر"), ui.T("Switches the whole app between AMOLED black and white. It is remembered next time.", "بيبدّل البرنامج كله بين الأسود (AMOLED) والأبيض. وبيتحفظ للمرة الجاية.")),
        (ui.T("Language", "اللغة"), ui.T("Arabic or English. Arabic also flips the layout to right-to-left.", "عربي أو إنجليزي. العربي بيقلب الشاشة من اليمين لليسار.")),
        (ui.T("Font", "الخط"), ui.T("Pick your own font file (.ttf or .otf) for the whole app, Arabic included. The file is only read, never copied or installed. If the font is missing or broken, icona quietly goes back to the normal font. \"Default\" removes your choice.", "اختار ملف خط بتاعك (.ttf أو .otf) يتطبق على البرنامج كله بالعربي كمان. الملف بيتقرأ بس ومش بيتنسخ ولا بيتثبت. لو الخط ناقص أو بايظ البرنامج بيرجع للخط العادي لوحده. زر \"الافتراضي\" بيشيل اختيارك.")),
        (ui.T("Right-click menu", "قائمة الكليك يمين"), ui.T("Adds \"icona\" to the right-click menu of folders and video files in Explorer. It is written only for your Windows user (HKCU, no admin) and untick removes every key it wrote, so nothing is left behind.", "بيضيف \"icona\" لقائمة الكليك يمين للفولدرات وملفات الفيديو. بيتكتب لمستخدم ويندوز بتاعك بس (HKCU ومن غير أدمن)، ولما تشيل العلامة كل المفاتيح اللي كتبها بتتمسح ومفيش حاجة بتفضل.")),
        (ui.T("Invisible name", "الاسم غير المرئي"), ui.T("New folders, and the new folder around a video in the Video tab, are created with no visible name. Windows cannot use a truly empty name, so it uses blank spaces. Each new folder gets a different number of blank spaces, so 10 or more never clash. In the confirmation window you can turn it off for one batch and type a name.", "الفولدرات الجديدة، وفولدر الفيديو الجديد في تاب الفيديو، بتتعمل من غير اسم ظاهر. ويندوز مش بيقبل اسم فاضي تماما فبيستخدم مسافات فاضية. كل فولدر جديد ليه عدد مسافات مختلف فمش بيتعارضوا. وفي نافذة التأكيد تقدر توقفه لدفعة واحدة وتكتب اسم.")),
        (ui.T("Fit, Circle and Auto", "التوسيط والدائرة والتلقائي"), ui.T("Decides what happens to an image that is not square. Center keeps all of it, Crop cuts the edges, Stretch fills the square, As is never enlarges, Circle crops to a round icon with transparent corners, and Auto looks at each picture and picks the best of these itself. The confirm window shows each result, and what Auto chose and why, before you accept.", "بيحدد إيه اللي يحصل لو الصورة مش مربعة. التوسيط بيحافظ على الصورة كلها، القص بيقص الأطراف، التمديد بيملا المربع، زي ما هي من غير تكبير، والدائرة بتقص الصورة دايرة والأركان شفافة، والتلقائي بيبص على كل صورة ويختار أنسب وضع منهم. نافذة التأكيد بتعرض كل نتيجة، واللي اختاره التلقائي وليه، قبل ما تأكد.")),
        (ui.T("Permanently delete icon (red)", "مسح نهائي للأيقونة (أحمر)"), ui.T("Off (normal): Reset saves the icon as a normal picture (folder-icon.png) inside the folder and sends folder.ico to the Recycle Bin. On: Reset deletes folder.ico for good, with no Recycle Bin and no picture kept. Turning it on asks you to confirm.", "مطفي (الوضع العادي): الريسيت بيحفظ الأيقونة كصورة عادية (folder-icon.png) جوه المجلد وبيبعت folder.ico لسلة المحذوفات. شغّال: الريسيت بيمسح folder.ico نهائيا من غير سلة ومن غير ما يحتفظ بصورة. تشغيله بيطلب منك تأكيد.")),
        (ui.T("Reset square", "مربع الريسيت"), ui.T("Drop folders on it to take their custom icon off. Other settings in desktop.ini (like a localized name) are kept. Undo (the round arrow at the top) puts the icon back.", "اسحب عليه فولدرات عشان تشيل أيقونتها المخصصة. باقي إعدادات desktop.ini (زي الاسم) بتفضل. زر التراجع (السهم الدائري فوق) بيرجّع الأيقونة.")),
        (ui.T("Save icon as PNG", "حفظ الأيقونة كصورة PNG"), ui.T("Under the Reset square: drop a folder that has a custom icon (or click) to save that icon as a PNG file. Only icons stored as an .ico file are supported; an icon taken from a program file is reported, not guessed.", "تحت مربع الريسيت: اسحب فولدر ليه أيقونة مخصصة (أو اضغط) عشان تحفظ الأيقونة كملف PNG. بيدعم أيقونات ملف .ico بس، لو الأيقونة من ملف برنامج بيقولك ومش بيخمّن.")),
        (ui.T("Style", "الستايل"), ui.T("Next to the fit options: Size and Corners sliders, a colored border, a background behind transparent images, shadow and gloss, plus one-click templates (circle, rounded, shadow, gloss) with a live preview. It is remembered and also applies to Batch. It does not change ready .ico, EXE or DLL icons.", "جنب خيارات الملاءمة: سلايدر للحجم والحواف، إطار ملوّن، خلفية ورا الصور الشفافة، ظل ولمعة، وقوالب بضغطة (دائرة، مربع مدوّر، ظل، لمعة) مع معاينة مباشرة. بيتحفظ وبيشتغل مع الدفعة كمان. مبيغيّرش أيقونات .ico أو EXE أو DLL الجاهزة.")),
        (ui.T("Rename tab", "تبويب الأسماء"), ui.T("Drop files or a folder (its files are renamed) and write a formula such as {title} - {ep} - {resolution}. The title, episode, resolution and year are read from the old names; the site tag at the start is removed. Live cards show old and new names, nothing changes until you press Rename, and Undo takes it back. The Help button inside the tab explains every token.", "اسحب ملفات أو فولدر (بتتغير أسماء الملفات اللي جواه) واكتب معادلة زي {title} - {ep} - {resolution}. العنوان والحلقة والجودة والسنة بتتقرا من الأسماء القديمة، واسم الموقع في الأول بيتشال. كروت مباشرة بتوري القديم والجديد، ومفيش حاجة بتتغير غير لما تضغط غيّر الأسماء، والتراجع بيرجّعها. زرار الشرح جوه التبويب بيشرح كل رمز.")),
        (ui.T("Undo (round arrow)", "التراجع (السهم الدائري)"), ui.T("Takes back the last folder change: it restores the previous icon, or removes the folder icona created (only if it still holds nothing but icona files) and moves a video back. The last 10 changes are remembered, also after the app is closed. Songs and cover art are edited inside the file itself and are not part of this.", "بيلغي آخر تغيير على المجلدات: بيرجّع الأيقونة القديمة، أو يشيل المجلد اللي icona عمله (لو لسه مفيهوش غير ملفات icona) ويرجّع الفيديو مكانه. آخر 10 تغييرات بتتحفظ حتى بعد قفل البرنامج. الأغاني والغلاف بيتعدلوا جوه الملف نفسه ومش داخلين هنا.")),
        (ui.T("Batch tab", "تاب دفعة"), ui.T("Drop many folders at once. Each folder takes its icon from a picture inside it: the one named cover if there is one, otherwise the first picture by name. Folders with no picture are skipped and listed at the end. A problem in one folder never stops the others.", "اسحب فولدرات كتير مرة واحدة. كل فولدر بياخد أيقونته من صورة جواه: اللي اسمها cover لو موجودة، وإلا أول صورة بالترتيب. الفولدرات اللي مفيهاش صورة بتتخطى وبتتعرض في الآخر. مشكلة في فولدر واحد مش بتوقف الباقي.")),
        (ui.T("Cover art tab", "تاب الغلاف"), ui.T("Puts a picture inside a video or song file, like the cover box in Mp3tag, so Explorer can show it as the thumbnail. The file is edited in place, safely: a copy is made beside it, checked, and only then replaces the original. Videos: MP4, M4V, MOV, 3GP, 3G2, MKV, WebM, WMV. Songs: MP3, M4A, FLAC, OGG, OPUS, WMA, WAV, AAC, MKA. AVI and FLV have no cover standard. Whether Explorer shows the thumbnail depends on Windows and the format.", "بيحط صورة جوه ملف فيديو أو أغنية، زي مربع الغلاف في Mp3tag، عشان الإكسبلورر يعرضها كصورة مصغرة. الملف بيتعدل مكانه بأمان: بنعمل نسخة جنبه ونتأكد منها وبعدين بس بتستبدل الأصلي. الفيديو: MP4 وM4V وMOV و3GP وMKV وWebM وWMV. الأغاني: MP3 وM4A وFLAC وOGG وOPUS وWMA وWAV وAAC وMKA. صيغتا AVI وFLV ملهمش معيار غلاف. ظهور الصورة المصغرة في الإكسبلورر بيعتمد على ويندوز والصيغة.")),
        (ui.T("Songs (Audio tab)", "الأغاني (تاب أغنية)"), ui.T("Edits the cover, details and lyrics inside the song file itself, after checking the save. Synced lyrics keep their timings.", "بيعدل الغلاف والبيانات والكلمات جوه ملف الأغنية نفسه بعد التأكد من الحفظ. الكلمات المتزامنة بتحافظ على توقيتها.")),
        (ui.T("Check for updates", "التحقق من التحديثات"), ui.T("Looks on GitHub for a newer version. It only checks. A new file is downloaded only if you press Update, and it is verified before it replaces the app.", "بيشوف على GitHub لو فيه نسخة أحدث. هو بيتحقق بس. الملف الجديد مش بيتحمل إلا لما تضغط تحديث، وبيتأكد منه قبل ما يستبدل البرنامج.")),
        (ui.T("Contact (♘ button)", "التواصل (زر ♘)"), ui.T("Opens Ahmed Roza's WhatsApp and Instagram.", "بيفتح واتساب وإنستجرام أحمد روزا.")),
    };
    public ExplainDialog(Ui ui) : base(ui, ui.T("What each setting does", "وظيفة كل إعداد"), 440, 560)
    {
        var panel = new Panel { AutoScroll = true, BackColor = ui.Bg };
        Place(panel, 14, 56, 412, 490);
        int y = 0; int tw = 372;
        foreach (var (t, dsc) in Items(ui))
        {
            var a = new Label { Text = t, Font = Ui.F(10, FontStyle.Bold), ForeColor = ui.Gold, AutoSize = false, RightToLeft = ui.Rtl, TextAlign = ContentAlignment.TopLeft };
            var b = new Label { Text = dsc, ForeColor = ui.Ink, AutoSize = false, RightToLeft = ui.Rtl, TextAlign = ContentAlignment.TopLeft };
            int hb = b.GetPreferredSize(new Size(tw, 0)).Height + 4;
            int x = ui.Arabic ? 412 - 20 - tw : 6;
            a.SetBounds(x, y, tw, 24); b.SetBounds(x, y + 24, tw, hb);
            panel.Controls.Add(a); panel.Controls.Add(b);
            y += 24 + hb + 14;
        }
    }
}

public sealed class ContactDialog : Popup
{
    public ContactDialog(Ui ui) : base(ui, "Ahmed Roza", 360, 190)
    {
        Lbl(ui.T("Questions, ideas, or a bug? Message me.", "سؤال أو فكرة أو مشكلة؟ ابعتلي."), 20, 54, 320, 24, ui.Muted);
        Btn("WhatsApp", 20, 96, 150, 40, ui.Card, ui.Gold).Click += (_, _) => Open("https://wa.me/201095064150");
        Btn("Instagram", 190, 96, 150, 40, ui.Card, ui.Gold).Click += (_, _) => Open("https://www.instagram.com/ahmed_roza_");
    }
    void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception e) { MsgBox.Show(this, e.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); } }
}

public sealed class StoreMark : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public Color Gold { get; set; } = Color.Gold;
    public StoreMark() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); Cursor = Cursors.Hand; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Math.Min(Width, Height);
        using var ring = new Pen(Gold, 1.6f); g.DrawEllipse(ring, 1, 1, s - 3, s - 3);
        // shopping bag
        float bw = s * 0.42f, bh = s * 0.34f, bx = (s - bw) / 2, by = s * 0.40f;
        using var fill = new SolidBrush(Gold); g.FillRectangle(fill, bx, by, bw, bh);
        using var handle = new Pen(Gold, 1.4f); g.DrawArc(handle, bx + bw * 0.22f, by - bh * 0.62f, bw * 0.56f, bh * 1.0f, 180, 180);
    }
}

public sealed class AudioDialog : Popup
{
    readonly string path; readonly AudioInfo info; bool removeCover;
    readonly TextBox title = new(), artist = new(), album = new(), year = new(), lyrics = new();
    readonly DropTile coverTile = new(), lyricsTile = new(); readonly Label lyricsNote = new();
    readonly Button save, cancel;
    public bool Saved;
    public string LyricsText => lyrics.Text;
    public AudioDialog(Ui ui, string path, AudioInfo info) : base(ui, ui.T("Song details", "بيانات الأغنية"), 440, 620)
    {
        this.path = path; this.info = info;
        var fl = Lbl(Path.GetFileName(path), 20, 50, 400, 22, ui.Muted); fl.AutoEllipsis = true; fl.RightToLeft = RightToLeft.No;
        void Field(TextBox t, string label, int x, int y, int w, string text)
        {
            Lbl(label, x, y, w, 20, ui.Muted);
            t.BorderStyle = BorderStyle.FixedSingle; t.BackColor = ui.Card; t.ForeColor = ui.Ink; t.Text = text; t.RightToLeft = RightToLeft.No;
            Place(t, x, y + 22, w, 28);
        }
        Field(title, ui.T("Song title", "اسم الأغنية"), 20, 78, 400, info.Title);
        Field(artist, ui.T("Artist", "الفنان"), 20, 134, 400, info.Artist);
        Field(album, ui.T("Album", "الألبوم"), 20, 190, 290, info.Album);
        Field(year, ui.T("Year", "السنة"), 320, 190, 100, info.Year > 0 ? info.Year.ToString() : "");
        year.MaxLength = 4;
        Lbl(ui.T("Cover picture", "صورة الغلاف"), 20, 246, 120, 20, ui.Muted);
        Lbl(ui.T("Lyrics file", "ملف الكلمات"), 150, 246, 120, 20, ui.Muted);
        foreach (var tile in new[] { coverTile, lyricsTile }) { tile.Light = ui.Light; tile.Arabic = ui.Arabic; tile.Accent = ui.Gold; tile.BackColor = ui.Card; tile.AllowDrop = true; Place(tile, tile == coverTile ? 20 : 150, 270, 120, 120); Wire(tile); }
        coverTile.Glyph = DropTile.GlyphImage; coverTile.Headline = ui.T("Drop a cover image", "اسحب صورة الغلاف");
        lyricsTile.Glyph = DropTile.GlyphLyrics;
        coverTile.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.webp", Title = ui.T("Choose cover image", "اختار صورة الغلاف") };
            if (dlg.ShowDialog(this) == DialogResult.OK) SetCover(dlg.FileName);
        };
        lyricsTile.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Lyrics|*.srt;*.lrc;*.vtt;*.txt|All files|*.*", Title = ui.T("Choose lyrics file", "اختار ملف الكلمات") };
            if (dlg.ShowDialog(this) == DialogResult.OK) SetLyricsFile(dlg.FileName);
        };
        var removeBtn = Btn(ui.T("Remove cover", "حذف الغلاف"), 280, 270, 140, 34, ui.Card, ui.Ink);
        var clear = Btn(ui.T("Clear lyrics", "مسح الكلمات"), 280, 312, 140, 34, ui.Card, ui.Ink);
        lyricsNote.ForeColor = ui.Muted; lyricsNote.TextAlign = ContentAlignment.TopLeft; Place(lyricsNote, 280, 352, 140, 40);
        removeBtn.Click += (_, _) => { this.info.Cover = null; removeCover = true; ShowCover(); };
        clear.Click += (_, _) => { lyrics.Text = ""; };
        AllowDrop = true; Wire(this);
        Lbl(ui.T("Lyrics text (editable)", "نص الكلمات (تقدر تعدّله)"), 20, 398, 300, 20, ui.Muted);
        lyrics.Multiline = true; lyrics.ScrollBars = ScrollBars.Vertical; lyrics.AcceptsReturn = true; lyrics.BorderStyle = BorderStyle.FixedSingle; lyrics.WordWrap = true;
        lyrics.BackColor = ui.Card; lyrics.ForeColor = ui.Ink; lyrics.Text = (info.Lyrics ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"); lyrics.RightToLeft = ui.Rtl;
        lyrics.AllowDrop = true; Wire(lyrics);
        lyrics.TextChanged += (_, _) => ShowLyrics();
        Place(lyrics, 20, 420, 400, 130);
        ShowCover(); ShowLyrics(null);
        save = Btn(ui.T("Save into the song", "حفظ داخل الأغنية"), 20, 566, 200, 40, ui.Gold, ui.Light ? Color.White : Color.Black);
        cancel = Btn(ui.T("Cancel", "إلغاء"), 230, 566, 190, 40, ui.Card, ui.Ink);
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        save.Click += (_, _) => DoSave();
    }
    static string[] Paths(DragEventArgs e) => e.Data?.GetData(DataFormats.FileDrop) as string[] ?? [];
    static bool IsImage(string f) => new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(Path.GetExtension(f).ToLowerInvariant());
    static bool IsLyrics(string f) => AudioTags.LyricsExtensions.Contains(Path.GetExtension(f).ToLowerInvariant());
    // Every drop area (and the window itself) takes an image or a lyrics file and sends it to the right place.
    void Wire(Control c)
    {
        c.DragEnter += (_, e) => { var p = Paths(e); bool ok = p.Length == 1 && File.Exists(p[0]) && (IsImage(p[0]) || IsLyrics(p[0])); e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None; if (c is DropTile t) t.DragHot = ok; };
        c.DragLeave += (_, _) => { if (c is DropTile t) t.DragHot = false; };
        c.DragDrop += (_, e) =>
        {
            if (c is DropTile t) t.DragHot = false;
            var p = Paths(e); if (p.Length != 1) return; string f = p[0];
            // Handled after the drop has finished, so Explorer is released at once and no drag state is left behind.
            BeginInvoke(() => Accept(f));
        };
    }
    public void Accept(string f)
    {
        if (IsImage(f)) SetCover(f); else if (IsLyrics(f)) SetLyricsFile(f);
    }
    void SetCover(string file)
    {
        try { var (data, mime) = AudioTags.PrepareCover(file); info.Cover = data; info.CoverMime = mime; removeCover = false; ShowCover(); }
        catch (Exception e) { MsgBox.Show(this, e.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    void SetLyricsFile(string file)
    {
        try { var text = AudioTags.LyricsFromFile(file); lyrics.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"); ShowLyrics(Path.GetFileName(file)); }
        catch (Exception e) { MsgBox.Show(this, e.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    void ShowCover()
    {
        coverTile.Picture?.Dispose(); coverTile.Picture = null;
        if (info.Cover != null)
        {
            try { using var ms = new MemoryStream(info.Cover); using var b = new Bitmap(ms); coverTile.Picture = new Bitmap(b); }
            catch { coverTile.Headline = ui.T("Cover kept (no preview)", "الغلاف موجود (بدون معاينة)"); }
        }
        else coverTile.Headline = removeCover ? ui.T("Cover will be removed", "الغلاف هيتحذف") : ui.T("Drop a cover image", "اسحب صورة الغلاف");
        coverTile.Invalidate();
    }
    void ShowLyrics(string? from = null)
    {
        string t = lyrics.Text.Trim(); int lines = t.Length == 0 ? 0 : t.Replace("\r\n", "\n").Split('\n').Count(l => l.Trim().Length > 0);
        bool synced = t.Length > 0 && AudioTags.IsSynced(t);
        lyricsTile.Headline = from ?? (t.Length == 0 ? ui.T("Drop a lyrics file (SRT, LRC, TXT)", "اسحب ملف الكلمات (SRT, LRC, TXT)") : synced ? ui.T("Synced lyrics", "كلمات متزامنة") : ui.T("Lyrics", "الكلمات"));
        lyricsTile.Hint = t.Length == 0 ? "" : synced ? ui.T($"with timings, {lines} lines", $"بالأوقات، {lines} سطر") : ui.T($"plain text, {lines} lines", $"نص عادي، {lines} سطر");
        lyricsNote.Text = t.Length == 0 ? ui.T("No lyrics.", "مفيش كلمات.") : synced ? ui.T("Saved with every timing.", "هتتحفظ بكل الأوقات.") : ui.T("Saved as plain text.", "هتتحفظ كنص عادي.");
        lyricsTile.Invalidate();
    }
    void DoSave()
    {
        uint y = 0;
        string ys = year.Text.Trim();
        if (ys.Length > 0 && (!uint.TryParse(ys, out y) || y > 9999)) { MsgBox.Show(this, ui.T("Year must be a number like 2024.", "السنة لازم تكون رقم زي 2024."), "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        info.Title = title.Text; info.Artist = artist.Text; info.Album = album.Text; info.Year = y; info.Lyrics = lyrics.Text.Replace("\r\n", "\n");
        save.Enabled = false; cancel.Enabled = false; Cursor = Cursors.WaitCursor;
        try { AudioTags.Write(path, info, removeCover); Saved = true; DialogResult = DialogResult.OK; Close(); }
        catch (Exception e) { Cursor = Cursors.Default; save.Enabled = true; cancel.Enabled = true; MsgBox.Show(this, ui.T("Not saved. The original song was not changed.\r\n", "ما اتحفظش. الأغنية الأصلية ما اتغيرتش.\r\n") + e.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
