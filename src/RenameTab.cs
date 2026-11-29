using System.Drawing.Drawing2D;

namespace FolderIcon;

// Cards that show each item: the old name in a small box, the new name on top of it.
sealed class RenameCards : Control
{
    static readonly Dictionary<string, string> NoteAr = new()
    {
        ["no date in the name, left empty"] = "مفيش تاريخ في الاسم، اتساب فاضي", ["no number in the name, left empty"] = "مفيش رقم في الاسم، اتساب فاضي",
        ["no duration, left empty"] = "مفيش مدة، اتساب فاضي", ["no resolution, left empty"] = "مفيش جودة، اتساب فاضي", ["no codec, left empty"] = "مفيش كودك، اتساب فاضي", ["no bitrate, left empty"] = "مفيش بت ريت، اتساب فاضي",
        ["number over 99 kept as digits"] = "الرقم فوق 99 فضل أرقام", ["ordinal only up to 10, kept as digits"] = "الترتيبي لحد 10 بس، فضل رقم",
        ["numbered"] = "اتضاف رقم", ["not found"] = "مش موجود", ["pattern too slow"] = "النمط بطيء",
        ["a file with that name exists or is used twice"] = "الاسم مأخوذ", ["empty name"] = "اسم فاضي", ["characters not allowed in names"] = "حروف مش مسموحة في الأسماء",
        ["ends with a dot or space"] = "بينتهي بنقطة أو مسافة", ["reserved Windows name"] = "اسم محجوز في ويندوز", ["name too long"] = "الاسم طويل",
    };
    string Tr(string n) { if (!U.Arabic) return n; if (NoteAr.TryGetValue(n, out var a)) return a; var m = System.Text.RegularExpressions.Regex.Match(n, @"^(\d+) dates found$"); return m.Success ? m.Groups[1].Value + " تواريخ" : n; }
    public List<RenameRow> Rows = new(); public Ui U = null!; int scroll; float S => DeviceDpi / 96f;
    const int CardH = 44, Gap = 5;
    public RenameCards() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    int Total => Rows.Count * (CardH + Gap);
    int ViewH => (int)(Height / S);
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); scroll = Math.Clamp(scroll - Math.Sign(e.Delta) * 40, 0, Math.Max(0, Total - ViewH)); Invalidate(); }
    public void Reset() { scroll = Math.Clamp(scroll, 0, Math.Max(0, Total - ViewH)); Invalidate(); }
    static GraphicsPath RR(RectangleF r, float rad) { var p = new GraphicsPath(); float d = rad * 2; p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(U.Bg); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.ScaleTransform(S, S);
        float W = Width / S; bool rtl = U.Arabic;
        var fmt = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter, Alignment = rtl ? StringAlignment.Far : StringAlignment.Near, LineAlignment = StringAlignment.Center };
        if (Rows.Count == 0)
        {
            using var f0 = Ui.F(9); using var b0 = new SolidBrush(U.Muted);
            g.DrawString(U.T("Names will show here: old name, then the new name over it.", "الأسماء هتظهر هنا: الاسم القديم وفوقه الاسم الجديد."), f0, b0, new RectangleF(8, 8, W - 16, 40), new StringFormat { Alignment = rtl ? StringAlignment.Far : StringAlignment.Near });
            return;
        }
        using var fo = Ui.F(8f); using var fn = Ui.F(9.5f, FontStyle.Bold); using var fnote = Ui.F(7.5f);
        for (int i = 0; i < Rows.Count; i++)
        {
            float y = i * (CardH + Gap) - scroll; if (y + CardH < 0 || y > ViewH) continue;
            var r = Rows[i]; var card = new RectangleF(0, y, W - 8, CardH);
            using (var cp = RR(card, 9)) using (var cb = new SolidBrush(U.Card)) g.FillPath(cb, cp);
            Color accent = r.St switch { RenameRow.State.Change => U.Gold, RenameRow.State.Invalid or RenameRow.State.Clash or RenameRow.State.Missing => U.Light ? Color.FromArgb(165, 50, 40) : Color.FromArgb(241, 163, 153), _ => U.Muted };
            // old name: small box
            var oldBox = new RectangleF(card.X + 6, y + 4, card.Width - 12, 15);
            using (var ob = new SolidBrush(U.Edge)) using (var op = RR(oldBox, 5)) g.FillPath(ob, op);
            using (var br = new SolidBrush(U.Muted)) g.DrawString(r.Old, fo, br, new RectangleF(oldBox.X + 5, oldBox.Y, oldBox.Width - 10, oldBox.Height), fmt);
            // new name: on top, in a gold-edged box
            var newBox = new RectangleF(card.X + 6, y + 22, card.Width - 12, 18);
            if (r.St == RenameRow.State.Change) { using var nb = new SolidBrush(Ui.Blend(U.Card, accent, .16)); using var np = RR(newBox, 5); g.FillPath(nb, np); using var pen = new Pen(accent, 1f); g.DrawPath(pen, np); }
            string shown = r.St is RenameRow.State.Change ? r.New : r.St == RenameRow.State.Same ? U.T("no change", "بدون تغيير") : r.New;
            string note = Tr(r.Note);
            float noteW = note.Length > 0 ? Math.Min(190, note.Length * 5.2f + 8) : 0;
            using (var br = new SolidBrush(r.St == RenameRow.State.Same ? Ui.Blend(U.Muted, U.Bg, .3) : accent)) g.DrawString(shown, fn, br, new RectangleF(newBox.X + 5, newBox.Y, newBox.Width - 10 - noteW, newBox.Height), fmt);
            if (note.Length > 0)
            {
                Color nc = r.St == RenameRow.State.Change ? Color.FromArgb(U.Light ? 150 : 235, U.Light ? 110 : 200, 60) : accent;
                var nf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter, Alignment = rtl ? StringAlignment.Near : StringAlignment.Far, LineAlignment = StringAlignment.Center };
                using var nbru = new SolidBrush(nc); g.DrawString(note, fnote, nbru, new RectangleF(newBox.Right - noteW - 4, newBox.Y, noteW, newBox.Height), nf);
            }
        }
        // slim scroll thumb
        if (Total > ViewH) { float th = Math.Max(24, ViewH * ViewH / (float)Total), ty = (ViewH - th) * scroll / Math.Max(1, Total - ViewH); using var sb = new SolidBrush(U.Muted); g.FillRoundedRect(sb, W - 5, ty, 3, th); }
    }
}
static class GfxExt { public static void FillRoundedRect(this Graphics g, Brush b, float x, float y, float w, float h) { using var p = new GraphicsPath(); p.AddArc(x, y, w, w, 180, 180); p.AddArc(x, y + h - w, w, w, 0, 180); p.CloseFigure(); g.FillPath(b, p); } }

// The Rename section: drop files or folders, say what to find and what to put instead, watch the cards, apply.
public sealed class RenamePanel : Panel
{
    readonly Func<Ui> getUi; readonly Action changed; Ui U => getUi();
    readonly List<string> paths = new(); readonly RenameSpec spec = new(); string preview = "";
    readonly System.Windows.Forms.Timer debounce = new() { Interval = 160 };
    TextBox? tbFind, tbRepl, tbWord; RenameCards? cards; TextBox? tbPrev; Label? summary; DropTile? tile; Button? applyBtn;
    int builtFor = -1; bool rebuilding;
    public bool Busy;
    float S => DeviceDpi / 96f; int Sc(int v) => (int)Math.Round(v * S);

    public RenamePanel(Func<Ui> ui, Action onChanged) { spec.AddText = AppSettings.RenameWords; getUi = ui; changed = onChanged; debounce.Tick += (_, _) => { debounce.Stop(); Recompute(); }; SetStyle(ControlStyles.OptimizedDoubleBuffer, true); }

    public void Rebuild()
    {
        rebuilding = true; SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToList()) { Controls.Remove(c); c.Dispose(); }
        var ui = U; BackColor = ui.Bg; bool rtl = ui.Arabic; int W = 440;
        int X(int x, int w) => Sc(rtl ? W - x - w : x);
        Label Lb(string t, int x, int y, int w, int h, Color? col = null, float size = 8.5f, bool bold = false) { var l = new Label { Text = t, ForeColor = col ?? ui.Muted, BackColor = ui.Bg, Font = Ui.F(size, bold ? FontStyle.Bold : FontStyle.Regular), RightToLeft = ui.Rtl, TextAlign = rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft, AutoSize = false, Bounds = new Rectangle(X(x, w), Sc(y), Sc(w), Sc(h)) }; Controls.Add(l); return l; }
        TextBox Field(int x, int y, int w, string text, bool ro = false, Color? fore = null)
        {
            var host = new Panel { BackColor = ui.Card, Bounds = new Rectangle(X(x, w), Sc(y), Sc(w), Sc(26)) }; Controls.Add(host); Ui.Round(host, 8); host.Resize += (_, _) => Ui.Round(host, 8);
            var t = new TextBox { BorderStyle = BorderStyle.None, BackColor = ui.Card, ForeColor = fore ?? ui.Ink, Font = Ui.F(9.5f), RightToLeft = ui.Rtl, Text = text, ReadOnly = ro, Location = new Point(Sc(8), Sc(5)), Width = Sc(w - 16) };
            host.Controls.Add(t); return t;
        }
        Button Btn(string t, int x, int y, int w, int h, bool gold = false, float size = 8.5f)
        {
            var b = new Button { Text = t, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, UseVisualStyleBackColor = false, BackColor = gold ? ui.Gold : ui.Card, ForeColor = gold ? (ui.Light ? Color.White : Color.Black) : ui.Ink, Font = Ui.F(size, FontStyle.Bold), RightToLeft = ui.Rtl, Bounds = new Rectangle(X(x, w), Sc(y), Sc(w), Sc(h)) };
            b.FlatAppearance.BorderSize = 0; Controls.Add(b); Ui.Round(b, 8); b.Resize += (_, _) => Ui.Round(b, 8);
            var norm = b.BackColor; b.MouseEnter += (_, _) => { if (b.Enabled) b.BackColor = Ui.Blend(norm, ui.Light ? Color.Black : Color.White, ui.Light ? .07 : .10); }; b.MouseLeave += (_, _) => b.BackColor = norm; return b;
        }
        CheckBox Chk(string t, int x, int y, int w, bool v, Action<bool> set)
        {
            var c = new CheckBox { Text = t, Checked = v, ForeColor = ui.Ink, BackColor = ui.Bg, Cursor = Cursors.Hand, AutoSize = false, Font = Ui.F(8.5f), RightToLeft = ui.Rtl, Bounds = new Rectangle(X(x, w), Sc(y), Sc(w), Sc(24)) };
            c.CheckedChanged += (_, _) => { if (rebuilding) return; set(c.Checked); Queue(); }; Controls.Add(c); return c;
        }
        // drop square
        tile = new DropTile { Light = ui.Light, Accent = ui.Gold, Arabic = rtl, BackColor = ui.Card, Compact = true, AllowDrop = true, Bounds = new Rectangle(X(0, 440), 0, Sc(440), Sc(46)) };
        tile.Glyph = DropTile.GlyphStack; tile.AccessibleName = "Files and folders to rename";
        tile.Headline = ui.T("Drop files or folders here", "اسحب الملفات أو الفولدرات هنا"); tile.Hint = ui.T("or click to choose files", "أو اضغط لاختيار ملفات");
        tile.Click += (_, _) => PickFiles();
        tile.DragEnter += (_, e) => { var p = e.Data?.GetData(DataFormats.FileDrop) as string[]; bool ok = !Busy && p != null && p.Length > 0; e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None; tile.DragHot = ok; };
        tile.DragLeave += (_, _) => tile.DragHot = false;
        tile.DragDrop += (_, e) => { tile.DragHot = false; if (e.Data?.GetData(DataFormats.FileDrop) is string[] p) AddPaths(p); };
        Controls.Add(tile);
        // three boxes
        Lb(ui.T("1  Find", "١  دوّر على"), 0, 52, 84, 26, ui.Gold, 8.5f, true);
        tbFind = Field(88, 52, 352, spec.Find); tbFind.TextChanged += (_, _) => { if (rebuilding) return; spec.Find = tbFind.Text; Queue(); };
        Lb(ui.T("2  Put instead", "٢  حط بدله"), 0, 82, 84, 26, ui.Gold, 8.5f, true);
        tbRepl = Field(88, 82, 352, spec.Repl); tbRepl.TextChanged += (_, _) => { if (rebuilding) return; spec.Repl = tbRepl.Text; Queue(); };
        Lb(ui.T("3  Result", "٣  النتيجة"), 0, 112, 84, 26, ui.Gold, 8.5f, true);
        tbPrev = Field(88, 112, 352, preview, true, ui.Gold);
        // tokens
        var tok = new (string en, string ar, string t)[] { ("Name", "الاسم", "{name}"), ("Title", "العنوان", "{title}"), ("Episode", "الحلقة", "{ep}"), ("Number", "الرقم", "{num}"), ("Date", "التاريخ", "{date}"), ("Quality", "الجودة", "{resolution}"), ("Count", "ترقيم", "{n}") };
        for (int i = 0; i < tok.Length; i++) { var t = tok[i].t; var b = Btn(ui.T(tok[i].en, tok[i].ar), (int)(i * 63.5), 144, 58, 26, false, 7.5f); b.Click += (_, _) => Insert(t); }
        var tok2 = new (string en, string ar, string t)[] { ("Season", "الموسم", "{season}"), ("In words", "بالكلمة", "{num:word}"), ("Length", "المدة", "{duration}"), ("Added", "التحميل", "{created}"), ("Size", "الحجم", "{size}"), ("Folder", "الفولدر", "{folder}") };
        for (int i = 0; i < tok2.Length; i++) { var t = tok2[i].t; var b = Btn(ui.T(tok2[i].en, tok2[i].ar), i * 74, 174, 70, 26, false, 7.5f); b.Click += (_, _) => Insert(t); }
        var ex = Btn(ui.T("Examples", "أمثلة"), 0, 204, 84, 26, false, 8f); ex.Click += (_, _) => ShowExamples();
        var hp = Btn(ui.T("Help", "شرح"), 89, 204, 84, 26, false, 8f); hp.Click += (_, _) => ShowHelp();
        var fx = Btn(ui.T("Find {#}", "رقم متغيّر {#}"), 178, 204, 84, 26, false, 7.5f); fx.Click += (_, _) => { if (tbFind != null) { int p = tbFind.SelectionStart; tbFind.Text = tbFind.Text.Insert(p, "{#}"); tbFind.SelectionStart = p + 3; tbFind.Focus(); } };
        var clr = Btn("clear", 267, 204, 84, 26, false, 8f); clr.ForeColor = ui.Gold; clr.Click += (_, _) => Preset("clear");
        var clear = Btn(ui.T("Reset", "تصفير"), 356, 204, 84, 26, false, 8f); clear.ForeColor = ui.Light ? Color.FromArgb(165, 50, 40) : Color.FromArgb(241, 163, 153); clear.Click += (_, _) => ClearFields();
        // options
        Chk(ui.T("Regex", "Regex"), 0, 234, 90, spec.Regex, v => spec.Regex = v);
        Chk(ui.T("Match case", "حالة الأحرف"), 100, 234, 130, spec.MatchCase, v => spec.MatchCase = v);
        Chk(ui.T("Include extension", "مع الامتداد"), 240, 234, 200, spec.IncludeExt, v => spec.IncludeExt = v);
        Chk(ui.T("Dots, dashes, _ to spaces", "نقط وشرط و_ لمسافات"), 0, 258, 210, spec.Clean, v => spec.Clean = v);
        Chk(ui.T("Remove bracket text", "امسح اللي بين الأقواس"), 220, 258, 220, spec.StripBrackets, v => spec.StripBrackets = v);
        Chk(ui.T("Remove site tag at start", "امسح اسم الموقع من الأول"), 0, 282, 210, spec.StripSite, v => spec.StripSite = v);
        Chk(ui.T("Date out of {name}", "التاريخ برا {name}"), 220, 282, 120, spec.DateOutOfName, v => spec.DateOutOfName = v);
        Chk(ui.T("Number clashes", "ترقيم المتكرر"), 340, 282, 100, spec.AutoSuffix, v => spec.AutoSuffix = v);
        Chk(ui.T("Remove only the brackets ( ) [ ] { }, keep the words inside", "امسح علامات الأقواس بس ( ) [ ] { } وسيب الكلام اللي جواها"), 0, 306, 440, spec.StripBracketSigns, v => spec.StripBracketSigns = v);
        // simple box
        Lb(ui.T("Words", "كلمات"), 0, 334, 50, 26);
        tbWord = Field(52, 334, 170, spec.AddText); tbWord.TextChanged += (_, _) => { if (rebuilding) return; spec.AddText = tbWord.Text; AppSettings.RenameWords = spec.AddText; Queue(); };
        string[] modes = { ui.T("Off", "إيقاف"), ui.T("Remove", "احذف"), ui.T("Add at start", "ضيف في الأول"), ui.T("Add at end", "ضيف في الآخر") };
        string[] cases = { ui.T("Case: keep", "حروف: عادي"), "UPPER", "lower", "Capital" };
        var mb = Btn(modes[spec.AddMode], 228, 334, 104, 26, false, 8f); mb.Click += (_, _) => { spec.AddMode = (spec.AddMode + 1) % 4; mb.Text = modes[spec.AddMode]; Queue(); };
        var cb = Btn(cases[spec.CaseMode], 338, 334, 102, 26, false, 8f); cb.Click += (_, _) => { spec.CaseMode = (spec.CaseMode + 1) % 4; cb.Text = cases[spec.CaseMode]; Queue(); };
        string[] fm = { ui.T("Dropped folder: rename the files inside it", "الفولدر المسحوب: غيّر أسماء الملفات اللي جواه"), ui.T("Dropped folder: files inside + subfolders", "الفولدر المسحوب: الملفات + الفولدرات الفرعية"), ui.T("Dropped folder: rename the folder itself", "الفولدر المسحوب: غيّر اسم الفولدر نفسه") };
        var fb = Btn(fm[spec.FolderMode], 0, 364, 440, 26, false, 8f); fb.Click += (_, _) => { spec.FolderMode = (spec.FolderMode + 1) % 3; fb.Text = fm[spec.FolderMode]; Recompute(); };
        // cards
        summary = Lb("", 0, 392, 440, 18, ui.Muted, 8.5f);
        cards = new RenameCards { U = ui, Bounds = new Rectangle(X(0, 440), Sc(412), Sc(440), Sc(80)) }; Controls.Add(cards);
        applyBtn = Btn(ui.T("Rename", "غيّر الأسماء"), 0, 498, 440, 34, true, 9.5f); applyBtn.Click += async (_, _) => await ApplyNow();
        ResumeLayout(); rebuilding = false; builtFor = ui.Arabic ? 1 : 0; Recompute();
    }

    static readonly (string en, string ar, string formula)[] Presets =
    {
        ("Series", "مسلسل", "{title} - {ep} - {resolution}"),
        ("Movie", "فيلم", "{title} ({date}) - {resolution}"),
        ("Episode + year", "حلقة وسنة", "{title} - E{num} - {resolution} ({date})"),
        ("Arabic episode", "حلقة بالعربي", "{title} - الحلقة {num:word}"),
        ("Arabic ordinal", "الحلقة بالترتيب", "{title} - الحلقة {num:ordinal}"),
        ("Numbered", "مرقّم", "{n} - {name}"),
        ("Clear: extension only", "مسح الاسم: الامتداد بس", "clear"),
        ("Title only", "العنوان بس", "{title}"),
        ("Episode code only", "كود الحلقة بس", "{ep}"),
        ("Title and episode", "عنوان وحلقة", "{title} {ep}"),
        ("Title.episode", "عنوان.حلقة", "{title}.{ep}"),
        ("Season and episode", "موسم وحلقة", "{title} - S{season} - E{num}"),
        ("Plain words", "كلمات عادية", "{title} - Season {season} Episode {num:plain}"),
        ("Number first", "الرقم الأول", "{num} - {title}"),
        ("Quality in brackets", "الجودة بين أقواس", "{title} [{resolution}]"),
        ("Name and year", "الاسم والسنة", "{name} ({date})"),
        ("Year first", "السنة الأول", "{date} - {name}"),
        ("Count and title", "ترقيم وعنوان", "{n}. {title}"),
        ("Title and count", "عنوان وترقيم", "{title} - {n}"),
        ("Name and count", "الاسم وترقيم", "{name} - {n}"),
        ("Episode in Arabic words", "الحلقة بالكلمة", "الحلقة {num:word}"),
        ("Season folder style", "شكل فولدر موسم", "{title} S{season}E{num}"),
        ("Short series", "مسلسل مختصر", "{title} {ep} {resolution}"),
        ("Keep the name", "سيب الاسم", "{name}"),
        ("Title, year, quality", "عنوان وسنة وجودة", "{title} {date} {resolution}"),
    };
    static string SampleName = "[Cima-Now.CoM] Anbar.El.Mout.S01E03.HD-720p.mp4";
    int exampleIdx = -1;
    void Preset(string formula) { spec.Find = ""; spec.Repl = formula; Rebuild(); }
    void ShowExamples()
    {
        try
        {
            string sample = paths.Count > 0 ? System.IO.Path.GetFileName(paths[0].TrimEnd('\\', '/')) : SampleName;
            if (paths.Count > 0 && Directory.Exists(paths[0])) sample = SampleName;
            using var d = new RenameExamples(U, sample, Presets.Select(p => (U.Arabic ? p.ar : p.en, p.formula)).ToArray(), f => Preset(f)); d.ShowDialog(FindForm());
        }
        catch (Exception ex) { MsgBox.Show(FindForm(), ex.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    void ShowHelp() { try { using var d = new RenameHelp(U, Array.Empty<(string, string)>(), f => Preset(f)); d.ShowDialog(FindForm()); } catch (Exception ex) { MsgBox.Show(FindForm(), ex.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); } }
    void Queue() { debounce.Stop(); debounce.Start(); }
    void Insert(string t)
    {
        if (tbRepl == null) return; int p = tbRepl.SelectionStart; tbRepl.Text = tbRepl.Text.Insert(p, t); tbRepl.SelectionStart = p + t.Length; tbRepl.Focus();
    }
    void ClearFields()
    {
        spec.Find = spec.Repl = spec.AddText = ""; AppSettings.RenameWords = ""; spec.FolderMode = 0; spec.StripSite = true; spec.AddMode = 0; spec.CaseMode = 0; spec.Regex = spec.MatchCase = spec.IncludeExt = spec.Clean = spec.StripBrackets = spec.StripBracketSigns = false; spec.DateOutOfName = true; spec.AutoSuffix = true;
        Rebuild();
    }
    void PickFiles()
    {
        if (Busy) return; using var d = new OpenFileDialog { Multiselect = true, Title = U.T("Choose files to rename", "اختار ملفات لتغيير أسمائها") };
        if (d.ShowDialog(FindForm()) == DialogResult.OK) AddPaths(d.FileNames);
    }
    void AddPaths(string[] p) { foreach (var x in p) if (!paths.Contains(x, StringComparer.OrdinalIgnoreCase)) paths.Add(x); Recompute(); }

    List<RenameRow> rows = new();
    void Recompute()
    {
        if (cards == null || tbPrev == null) return;
        string? err = null;
        try { rows = RenameEngine.Plan(RenameEngine.Expand(paths, spec.FolderMode), spec, out err); }
        catch (Exception ex) { rows = new(); err = ex.Message; }
        cards.Rows = rows; cards.Reset();
        int ch = rows.Count(r => r.St == RenameRow.State.Change), clash = rows.Count(r => r.St == RenameRow.State.Clash), bad = rows.Count(r => r.St is RenameRow.State.Invalid or RenameRow.State.Missing);
        var first = rows.FirstOrDefault(r => r.St == RenameRow.State.Change) ?? rows.FirstOrDefault();
        tbPrev.Text = err != null ? U.T("Pattern error: ", "خطأ في النمط: ") + err : first == null ? "" : first.New;
        tbPrev.ForeColor = err != null ? (U.Light ? Color.FromArgb(165, 50, 40) : Color.FromArgb(241, 163, 153)) : U.Gold;
        summary!.Text = rows.Count == 0 ? U.T("No items yet.", "لسه مفيش عناصر.") :
            U.T($"{rows.Count} items: {ch} will change", $"{rows.Count} عنصر: {ch} هيتغير") + (clash > 0 ? U.T($", {clash} skipped (name taken)", $"، {clash} اتخطى (الاسم مأخوذ)") : "") + (bad > 0 ? U.T($", {bad} problem", $"، {bad} مشكلة") : "");
        applyBtn!.Enabled = !Busy && err == null && ch > 0;
        applyBtn.ForeColor = applyBtn.Enabled ? (U.Light ? Color.White : Color.Black) : U.Muted;
        applyBtn.BackColor = applyBtn.Enabled ? U.Gold : U.Card;
    }

    async Task ApplyNow()
    {
        if (Busy) return; Recompute();
        var run = rows.Where(r => r.WillRun).ToList(); if (run.Count == 0) return;
        int skip = rows.Count - run.Count;
        string q = U.T($"Rename {run.Count} item(s)?\r\n\r\nExample: {run[0].Old}\r\n-> {run[0].New}" + (skip > 0 ? $"\r\n\r\n{skip} will be left as they are." : "") + "\r\n\r\nYou can undo this with the round arrow at the top.",
                       $"تغيير أسماء {run.Count} عنصر؟\r\n\r\nمثال: {run[0].Old}\r\n<- {run[0].New}" + (skip > 0 ? $"\r\n\r\n{skip} هيفضلوا زي ما هم." : "") + "\r\n\r\nتقدر ترجّعها بالسهم الدايري فوق.");
        if (MsgBox.Show(FindForm(), q, "icona", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int done; List<string> problems;
        try { (done, problems) = RenameEngine.Apply(run); }
        catch (Exception ex) { MsgBox.Show(FindForm(), U.T("Rename stopped: ", "التغيير وقف: ") + ex.Message, "icona", MessageBoxButtons.OK, MessageBoxIcon.Warning); Recompute(); return; }
        paths.Clear(); foreach (var r in run.Where(x => !problems.Any(p => p.StartsWith(x.Old + ":")))) paths.Add(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(r.Path)!, r.New));
        paths.Clear(); changed(); Recompute();
        string msg = U.T($"Renamed {done} item(s).", $"اتغيّرت أسماء {done} عنصر.");
        if (problems.Count > 0) msg += U.T("\r\n\r\nNot renamed:\r\n", "\r\n\r\nمتغيّرتش:\r\n") + string.Join("\r\n", problems.Take(8)) + (problems.Count > 8 ? "\r\n..." : "");
        MsgBox.Show(FindForm(), msg, "icona", MessageBoxButtons.OK, problems.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        await Task.CompletedTask;
    }

    // test hooks
    public void TestSet(Action<RenameSpec> f) { f(spec); Rebuild(); }
    public void TestAdd(params string[] p) => AddPaths(p);
    public string TestPreview => tbPrev?.Text ?? "";
}

public sealed class RenameHelp : Popup
{
    public RenameHelp(Ui ui, (string name, string formula)[] presets, Action<string> pick) : base(ui, ui.T("Rename help", "شرح تغيير الأسماء"), 440, 610)
    {
        string txt = ui.T(
            "Drop files, or a folder: its files are renamed (not the folder). The Dropped folder button switches that. Write a formula in box 2, box 3 shows the first result and the cards show every item. Nothing changes until you press Rename, and the round arrow at the top takes it back.\r\n\r\n" +
            "Tokens: {name} old name. {title} series or movie name. {ep} S01E03. {season} 01. {num} episode number (also {num:plain}, {num:word}, {num:ordinal}). {date} year or date written in the old name. {resolution} 720p. {n} 01, 02, 03. {duration}. {created} {modified} {today} (add a format: {created:yyyy}). {size}. {ext}. {folder}. {codec}. {bitrate}.\r\n\r\n" +
            "A value that is missing is left empty and empty () are removed. Find {#}: E{#} finds E01, E02...; use {#:word} in box 2. Words: one or several, with commas, are removed from every name (remembered).",
            "اسحب ملفات أو فولدر: بتتغير أسماء الملفات اللي جواه (مش الفولدر). زرار الفولدر المسحوب بيغيّر ده. اكتب معادلة في الصندوق ٢، والصندوق ٣ بيوريك أول نتيجة والكروت بتوريك كل العناصر. مفيش حاجة بتتغير غير لما تضغط غيّر الأسماء، والسهم الدايري فوق بيرجّعها.\r\n\r\n" +
            "الرموز: {name} الاسم القديم. {title} اسم المسلسل أو الفيلم. {ep} S01E03. {season} 01. {num} رقم الحلقة (وكمان {num:plain} و{num:word} و{num:ordinal}). {date} السنة أو التاريخ المكتوب في الاسم القديم. {resolution} 720p. {n} 01 و02 و03. {duration} المدة. {created} {modified} {today} (ضيف شكل: {created:yyyy}). {size} الحجم. {ext}. {folder}. {codec}. {bitrate}.\r\n\r\n" +
            "القيمة الناقصة بتتساب فاضية وبتتمسح () الفاضية. رقم متغيّر {#}: E{#} بيلاقي E01 وE02...؛ استخدم {#:word} في الصندوق ٢. الكلمات: واحدة أو كذا بفواصل بتتمسح من كل الأسماء (بتتحفظ).");
        var l = Lbl(txt, 20, 56, 400, 330, ui.Ink, 8.5f); l.TextAlign = ui.Arabic ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
        Lbl(ui.T("The Examples button has a list of ready formulas, each with its result.", "زرار أمثلة فيه قايمة معادلات جاهزة وقدام كل واحدة نتيجتها."), 20, 392, 400, 44, ui.Gold, 9, true).TextAlign = ui.Arabic ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
        var done = Btn(ui.T("Close", "إغلاق"), 20, 574, 400, 30, ui.Gold, ui.Light ? Color.White : Color.Black); done.Click += (_, _) => Close();
    }
}


// A list of ready formulas. Each row shows the formula and what it gives for a sample name; a click puts it in box 2.
public sealed class RenameExamples : Popup
{
    sealed class Row : Control
    {
        public string Name = "", Formula = "", Result = ""; public Ui U = null!; bool hot;
        public Row() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Parent?.BackColor ?? U.Bg); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var r = new Rectangle(0, 2, Width, Height - 4); using (var gp = new GraphicsPath()) { int d = 14; gp.AddArc(r.X, r.Y, d, d, 180, 90); gp.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90); gp.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90); gp.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90); gp.CloseFigure(); using var b = new SolidBrush(hot ? Ui.Blend(U.Card, U.Light ? Color.Black : Color.White, .08) : U.Card); g.FillPath(b, gp); }
            using var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap | (U.Arabic ? StringFormatFlags.DirectionRightToLeft : 0) };
            using var f1 = Ui.F(8f); using var f2 = Ui.F(9f, FontStyle.Bold);
            using var b1 = new SolidBrush(U.Muted); using var b2 = new SolidBrush(U.Gold);
            var l1 = new RectangleF(10, 5, Width - 20, 18); var l2 = new RectangleF(10, 24, Width - 20, 22);
            g.DrawString(Name + ":  " + Formula, f1, b1, l1, sf); g.DrawString(Result, f2, b2, l2, sf);
        }
    }
    public RenameExamples(Ui ui, string sample, (string name, string formula)[] items, Action<string> pick) : base(ui, ui.T("Examples", "أمثلة"), 440, 610)
    {
        var l = Lbl(ui.T("Sample name: ", "اسم تجربة: ") + sample, 20, 50, 400, 36, ui.Muted, 8.5f); l.AutoEllipsis = true; l.TextAlign = ui.Arabic ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
        var host = new Panel { AutoScroll = true, BackColor = ui.Bg }; Place(host, 20, 92, 400, 464);
        int y = 0, pw = 400 - SystemInformation.VerticalScrollBarWidth - 2;
        foreach (var (n, f) in items)
        {
            string res = RenameEngine.Preview(sample, f);
            var row = new Row { Name = n, Formula = f, Result = res, U = ui, Bounds = new Rectangle(0, y, pw, 50) };
            string ff = f; row.Click += (_, _) => { pick(ff); DialogResult = DialogResult.OK; Close(); };
            host.Controls.Add(row); y += 54;
        }
        host.AutoScrollMinSize = new Size(0, y);
        var done = Btn(ui.T("Close", "إغلاق"), 20, 566, 400, 32, ui.Gold, ui.Light ? Color.White : Color.Black); done.Click += (_, _) => Close();
    }
}
