using System.Drawing.Drawing2D;

namespace FolderIcon;

// Themed replacement for the system message box: rounded, same colours as the app, AR/EN, a short fade-in and a soft pulse on the icon.
public static class MsgBox
{
    public static Ui? Current;   // the app's live theme/language
    public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) => Show(null, text, caption, buttons, icon);
    public static DialogResult Show(IWin32Window? owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, bool danger = false)
    {
        var ui = Current ?? new Ui();
        using var d = new MsgDialog(ui, text, caption, buttons == MessageBoxButtons.YesNo, icon, danger);
        return owner == null ? d.ShowDialog() : d.ShowDialog(owner);
    }
}

sealed class MsgIcon : Control
{
    public MessageBoxIcon Kind; public Color Accent; public bool Anim; float pulse = 0f; readonly System.Windows.Forms.Timer t = new() { Interval = 33 };
    public MsgIcon() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); t.Tick += (_, _) => { pulse += .06f; if (pulse > 2.4f) { pulse = 0; t.Stop(); } Invalidate(); }; }
    public void Start() { if (Anim) t.Start(); }
    protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.Black);
        float s = Math.Min(Width, Height); float cx = Width / 2f, cy = Height / 2f, r = s * .36f;
        if (pulse > 0 && pulse < 2.4f)
        {
            float k = pulse / 2.4f; float rr = r + s * .14f * k; using var pp = new Pen(Color.FromArgb((int)(130 * (1 - k)), Accent), 2.2f); g.DrawEllipse(pp, cx - rr, cy - rr, rr * 2, rr * 2);
        }
        using (var glow = new Pen(Color.FromArgb(46, Accent), 5f)) g.DrawEllipse(glow, cx - r, cy - r, r * 2, r * 2);
        using var ring = new Pen(Accent, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawEllipse(ring, cx - r, cy - r, r * 2, r * 2);
        using var br = new SolidBrush(Accent);
        switch (Kind)
        {
            case MessageBoxIcon.Error: case MessageBoxIcon.Warning:
                g.DrawLine(ring, cx, cy - r * .5f, cx, cy + r * .12f); g.FillEllipse(br, cx - 2, cy + r * .38f, 4.4f, 4.4f); break;
            case MessageBoxIcon.Question:
                using (var f = Ui.F(s * .30f, FontStyle.Bold)) TextRenderer.DrawText(g, "?", f, new Rectangle(0, 0, Width, Height), Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); break;
            default:
                g.FillEllipse(br, cx - 2.2f, cy - r * .52f, 4.4f, 4.4f); g.DrawLine(ring, cx, cy - r * .12f, cx, cy + r * .5f); break;
        }
    }
}

public sealed class MsgDialog : Popup
{
    readonly MsgIcon icon = new(); readonly System.Windows.Forms.Timer fade = new() { Interval = 16 };
    public MsgDialog(Ui ui, string text, string caption, bool yesNo, MessageBoxIcon kind, bool danger) : base(ui, caption.Length == 0 ? "icona" : caption, 440, 200)
    {
        bool bad = kind is MessageBoxIcon.Error or MessageBoxIcon.Warning || danger;
        Color red = ui.Light ? Color.FromArgb(165, 50, 40) : Color.FromArgb(241, 120, 108);
        Color accent = bad ? red : ui.Gold;
        int textW = 440 - 40 - 64 - 14, scale = Math.Max(96, DeviceDpi);
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | (ui.Arabic ? TextFormatFlags.RightToLeft : 0);
        int th;
        using (var f = Ui.F(9.5f)) th = (int)Math.Ceiling(TextRenderer.MeasureText(text, f, new Size((int)(textW * scale / 96.0), 4000), flags).Height * 96.0 / scale) + 4;
        int shown = Math.Min(Math.Max(th, 56), 250);
        var msg = new Label { Text = text, ForeColor = ui.Ink, Font = Ui.F(9.5f), AutoSize = false, TextAlign = ContentAlignment.TopLeft, RightToLeft = ui.Rtl, UseMnemonic = false };
        if (th > 250)
        {
            var pan = new Panel { AutoScroll = true, BackColor = ui.Bg }; Place(pan, 20 + 64 + 14, 62, textW, shown);
            msg.SetBounds(0, 0, textW - 20, th); pan.Controls.Add(msg);
        }
        else Place(msg, 20 + 64 + 14, 62, textW, shown);
        icon.Kind = kind; icon.Accent = accent; icon.Anim = Ui.Anim; Place(icon, 20, 60, 64, 64);
        int by = 62 + shown + 22;
        Button first;
        if (yesNo)
        {
            var yes = Btn(ui.T("Yes", "نعم"), 440 - 20 - 110, by, 110, 36, danger ? red : ui.Gold, ui.Light ? Color.White : Color.Black);
            var no = Btn(ui.T("No", "لا"), 440 - 20 - 110 - 10 - 110, by, 110, 36, ui.Card, ui.Ink);
            yes.Click += (_, _) => { DialogResult = DialogResult.Yes; Close(); }; no.Click += (_, _) => { DialogResult = DialogResult.No; Close(); };
            first = danger ? no : yes;
        }
        else
        {
            var ok = Btn(ui.T("OK", "تمام"), 440 - 20 - 120, by, 120, 36, bad ? ui.Card : ui.Gold, bad ? ui.Ink : (ui.Light ? Color.White : Color.Black));
            ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); }; first = ok;
        }
        ClientSize = new Size(440, by + 36 + 22); Height = (int)Math.Round((by + 36 + 22) * DeviceDpi / 96.0);
        AcceptButton = first; first.Select();
        Opacity = Ui.Anim ? 0 : 1;
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e); icon.Start();
        if (!Ui.Anim) return;
        fade.Tick += (_, _) => { Opacity = Math.Min(1, Opacity + .16); if (Opacity >= 1) fade.Stop(); }; fade.Start();
    }
    protected override void Dispose(bool disposing) { if (disposing) fade.Dispose(); base.Dispose(disposing); }
}
