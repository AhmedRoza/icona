using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace FolderIcon;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_,e)=>MsgBox.Show(e.Exception.Message,"icona",MessageBoxButtons.OK,MessageBoxIcon.Error);
        string? startFolder=null;if(args.Length==2&&args[0]=="--folder"&&Directory.Exists(args[1]))startFolder=args[1];
        else if(args.Length==1&&Directory.Exists(args[0]))startFolder=args[0];
        string? startVideo=null;if(args.Length==2&&args[0]=="--video"&&File.Exists(args[1]))startVideo=args[1];
        Application.Run(new MainForm(startFolder,startVideo));
    }
}

public sealed class GlyphButton : Button
{
    public Action<Graphics,Rectangle,Color>? Glyph; public bool Spin;
    float angle; bool over; readonly System.Windows.Forms.Timer spin=new(){Interval=20};
    public GlyphButton(){spin.Tick+=(_,_)=>{float goal=over?60:0;angle+=(goal-angle)*.25f;if(Math.Abs(goal-angle)<1){angle=goal;if(!over)spin.Stop();}Invalidate();};}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;if(Spin&&Ui.Anim)spin.Start();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;if(Spin&&Ui.Anim)spin.Start();}
    protected override void Dispose(bool d){if(d)spin.Dispose();base.Dispose(d);}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;if(Spin&&angle!=0){e.Graphics.TranslateTransform(Width/2f,Height/2f);e.Graphics.RotateTransform(angle);e.Graphics.TranslateTransform(-Width/2f,-Height/2f);}Glyph?.Invoke(e.Graphics,ClientRectangle,ForeColor);}
}

public sealed class MainForm : Form
{
    readonly Ui ui=new();
    bool light{get=>ui.Light;set=>ui.Light=value;}
    bool arabic{get=>ui.Arabic;set=>ui.Arabic=value;}
    Color Bg=>ui.Bg; Color Card=>ui.Card; Color Muted=>ui.Muted; Color Gold=>ui.Gold; Color Ink=>ui.Ink;
    readonly System.Windows.Forms.Timer hoverTimer=new(){Interval=16};
    readonly Dictionary<Button,Color> baseColors=new(),hoverTargets=new();
    string? lastExportDir;
    bool existing, video, audioMode, coverMode, batchMode, renameMode, busy, loaded; int renameKey=-1; RenamePanel renamePanel=null!; readonly Button renameBtn=new(); string? outputOverride;
    string? pendingIcon;
    readonly GlyphButton close=new(), minimize=new(), undo=new();
    readonly Button coverBtn=new(), batchBtn=new(), embedBtn=new(), styleBtn=new();
    readonly DropTile coverMedia=new(), coverPic=new(), batchTile=new(), exportTile=new(); readonly Label coverInfo=new(), coverNote=new(), batchNote=new();
    string? coverMediaPath, coverPicPath; CoverImage? coverImage; Bitmap? coverPicBmp, coverOldBmp; int undoCount;
    readonly Button create=new(), apply=new(), audioBtn=new(), browse=new(), choose=new(), videoBtn=new(), batchExport=new(), openIcons=new(), refreshIcons=new(), restartExplorer=new(), defaultPath=new();
    readonly DropTile resetTile=new(); readonly Panel tabBar=new(); readonly System.Windows.Forms.Timer barTimer=new(){Interval=16}; Rectangle barTarget; bool pulseOk;
    readonly GlyphButton gear=new(), contact=new();
    readonly Panel resizePanel=new();readonly Label resizeLabel=new();
    readonly RadioButton fitCenter=new(),fitCrop=new(),fitStretch=new(),fitAsIs=new(),fitCircle=new(),fitAuto=new();ImageFit imageFit=ImageFit.Stretch;
    readonly Label title=new(), subtitle=new(), pathLabel=new(), status=new();
    readonly PictureBox logo=new(); readonly DropCard drop=new();
    readonly ProgressBar progress=new(); readonly System.Windows.Forms.Timer feedbackTimer=new(){Interval=6500};
    string statusEn="Ready. Your original images stay unchanged.", statusAr="جاهز. ملفات الصور الأصلية مش هتتغير.";
    readonly string? startFolder, startVideo;
    readonly LinkLabel store=new(), update=new(); readonly StoreMark storeMark=new(); UpdateInfo? updateInfo;
    public static string AppVersion=>(Assembly.GetExecutingAssembly().GetName().Version??new Version(1,0,0)).ToString(3);
    public MainForm(string? startFolder=null,string? startVideo=null)
    {
        this.startFolder=startFolder;this.startVideo=startVideo;MsgBox.Current=ui;
        AppSettings.Load();
        if(AppSettings.Font!=null)Fonts.Apply(AppSettings.Font);
        arabic=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ar";
        if(AppSettings.Lang is "ar" or "en") arabic=AppSettings.Lang=="ar";
        light=AppSettings.Theme=="light";
        Text="icona"; ClientSize=new Size(480,668); AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.CenterScreen; BackColor=Bg; ForeColor=Color.White;
        Font=Ui.F(9); DoubleBuffered=true;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FolderIcon.AppIcon.ico")) if(stream!=null) Icon=new Icon(stream);
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FolderIcon.AppLogo.png")) if(stream!=null) logo.Image=new Bitmap(stream);
        logo.SizeMode=PictureBoxSizeMode.Zoom; Controls.Add(logo);
        title.Font=Ui.F(15,FontStyle.Bold); Controls.Add(title);
        subtitle.ForeColor=Muted; Controls.Add(subtitle);
        hoverTimer.Tick+=(_,_)=>TickHover();
        ButtonBase(minimize,"",new Rectangle(401,20,28,30),Bg); minimize.Glyph=DrawMinimize; minimize.AccessibleName="Minimize"; minimize.Click+=(_,_)=>WindowState=FormWindowState.Minimized;
        ButtonBase(close,"",new Rectangle(435,20,28,30),Bg); close.Glyph=DrawClose; close.AccessibleName="Close"; close.Click+=(_,_)=>{if(!busy)Close();};
        foreach(var g in new GlyphButton[]{gear,contact}){ButtonBase(g,"",new Rectangle(0,20,38,30),Card);}
        gear.Spin=true;gear.Glyph=DrawGear;gear.AccessibleName="Settings";gear.Click+=async(_,_)=>await OpenSettings();
        contact.Text="\u2658";contact.Font=new Font("Segoe UI Symbol",13);contact.AccessibleName="Contact";contact.Click+=(_,_)=>{using var d=new ContactDialog(ui);d.ShowDialog(this);};
        foreach(Control c in new Control[]{this,title,subtitle,logo})c.MouseDown+=DragWindow;
        ButtonBase(renameBtn,"",new Rectangle(0,86,70,34),Card);renameBtn.Click+=(_,_)=>SetRename();renamePanel=new RenamePanel(()=>ui,()=>RefreshUndo()){Visible=false};Controls.Add(renamePanel);ButtonBase(coverBtn,"",new Rectangle(0,86,70,34),Card);ButtonBase(batchBtn,"",new Rectangle(0,86,70,34),Card);coverBtn.Click+=(_,_)=>SetCover();batchBtn.Click+=(_,_)=>SetBatch();
        ButtonBase(undo,"",new Rectangle(0,20,38,30),Card);undo.Glyph=DropTile.GlyphUndo;undo.Click+=async(_,_)=>await UndoClick();
        ButtonBase(create,"",new Rectangle(20,86,140,34),Card); ButtonBase(apply,"",new Rectangle(170,86,140,34),Card); ButtonBase(videoBtn,"",new Rectangle(320,86,140,34),Card);
        ButtonBase(audioBtn,"",new Rectangle(0,86,104,34),Card);
        create.Click+=(_,_)=>SetMode(false);apply.Click+=(_,_)=>SetMode(true);videoBtn.Click+=(_,_)=>SetMode(true,true);audioBtn.Click+=(_,_)=>SetAudio();
        tabBar.Height=3;Controls.Add(tabBar);barTimer.Tick+=(_,_)=>TickBar();revealTimer.Tick+=(_,_)=>TickReveal();
        drop.BackColor=Card;drop.ForeColor=Gold;Controls.Add(drop);
        drop.AllowDrop=true;drop.DragEnter+=DragIn;drop.DragLeave+=(_,_)=>{drop.Hover=false;};drop.DragDrop+=(_,e)=>{drop.Hover=false;var dropped=Paths(e);Deferred(()=>HandlePaths(dropped));};
        drop.Click+=async(_,_)=>await Pick();drop.KeyDown+=async(_,e)=>{if(e.KeyCode is Keys.Enter or Keys.Space){e.Handled=true;await Pick();}};
        pathLabel.ForeColor=Muted;pathLabel.AutoEllipsis=true;Controls.Add(pathLabel);
        ButtonBase(choose,"",new Rectangle(354,349,106,28),Card);choose.Click+=(_,_)=>{using var dlg=new FolderBrowserDialog{InitialDirectory=outputOverride??"",Description=arabic?"مكان إنشاء المجلدات":"New folders location",UseDescriptionForTitle=true};if(dlg.ShowDialog(this)==DialogResult.OK){outputOverride=dlg.SelectedPath;Localize();}};
        ButtonBase(defaultPath,"",new Rectangle(262,349,86,28),Card);defaultPath.Click+=(_,_)=>{outputOverride=null;Localize();};
        ButtonBase(browse,"",new Rectangle(20,390,216,36),Gold);browse.ForeColor=Bg;browse.Click+=async(_,_)=>await Pick();
        Controls.Add(resetTile);resetTile.AllowDrop=true;resetTile.Glyph=DropTile.GlyphUndo;resetTile.Danger=true;resetTile.AccessibleName="Reset folder icon";
        resetTile.Click+=async(_,_)=>{if(busy)return;using var dlg=new FolderBrowserDialog{Description=arabic?"اختار المجلد لإزالة الأيقونة":"Choose folder to reset",UseDescriptionForTitle=true};if(dlg.ShowDialog(this)==DialogResult.OK)await ResetFolders(new[]{dlg.SelectedPath});};
        resetTile.DragEnter+=(_,e)=>{var p=Paths(e);bool ok=!busy&&p.Length>0&&p.All(Directory.Exists);e.Effect=ok?DragDropEffects.Link:DragDropEffects.None;resetTile.DragHot=ok;};
        resetTile.DragLeave+=(_,_)=>resetTile.DragHot=false;
        resetTile.DragDrop+=(_,e)=>{resetTile.DragHot=false;var dropped=Paths(e);Deferred(()=>ResetFolders(dropped));};
        Controls.Add(exportTile);exportTile.Compact=true;exportTile.Glyph=DropTile.GlyphExport;exportTile.AllowDrop=true;exportTile.AccessibleName="Save folder icon as PNG";
        exportTile.Click+=async(_,_)=>await ExportPngPick();
        exportTile.DragEnter+=(_,e)=>{var p=Paths(e);bool ok=!busy&&p.Length>0&&p.All(Directory.Exists);e.Effect=ok?DragDropEffects.Copy:DragDropEffects.None;exportTile.DragHot=ok;};
        exportTile.DragLeave+=(_,_)=>exportTile.DragHot=false;exportTile.DragDrop+=(_,e)=>{exportTile.DragHot=false;var dropped=Paths(e);Deferred(()=>ExportPng(dropped));};
        foreach(var t in new[]{coverMedia,coverPic,batchTile}){Controls.Add(t);t.AllowDrop=true;t.Visible=false;}
        coverMedia.Glyph=DropTile.GlyphMedia;coverPic.Glyph=DropTile.GlyphImage;batchTile.Glyph=DropTile.GlyphStack;
        coverMedia.AccessibleName="Video or song file";coverPic.AccessibleName="Cover picture";batchTile.AccessibleName="Folders to style";
        coverMedia.Click+=(_,_)=>PickCoverMedia();coverPic.Click+=(_,_)=>PickCoverPic();
        foreach(var t in new[]{coverMedia,coverPic}){t.DragEnter+=(_,e)=>{var p=Paths(e);bool ok=!busy&&p.Length==1&&File.Exists(p[0])&&(CoverArt.IsMedia(p[0])||CoverArt.IsImage(p[0]));e.Effect=ok?DragDropEffects.Copy:DragDropEffects.None;t.DragHot=ok;};t.DragLeave+=(_,_)=>t.DragHot=false;t.DragDrop+=(_,e)=>{t.DragHot=false;var d=Paths(e);Deferred(()=>CoverDrop(d));};}
        batchTile.Click+=async(_,_)=>await BatchPick();
        batchTile.DragEnter+=(_,e)=>{var p=Paths(e);bool ok=!busy&&p.Length>0&&p.All(Directory.Exists);e.Effect=ok?DragDropEffects.Copy:DragDropEffects.None;batchTile.DragHot=ok;};
        batchTile.DragLeave+=(_,_)=>batchTile.DragHot=false;batchTile.DragDrop+=(_,e)=>{batchTile.DragHot=false;var d=Paths(e);Deferred(()=>BatchRun(d));};
        foreach(var l in new[]{coverInfo,coverNote,batchNote}){l.ForeColor=Muted;l.AutoSize=false;l.Visible=false;Controls.Add(l);}
        ButtonBase(embedBtn,"",new Rectangle(20,340,440,38),Gold);embedBtn.ForeColor=Bg;embedBtn.Visible=false;embedBtn.Click+=async(_,_)=>await EmbedCover();
        RefreshUndo();
        Controls.Add(resizePanel);
        ButtonBase(styleBtn,"",new Rectangle(0,0,100,24),Card);resizePanel.Controls.Add(styleBtn);styleBtn.Font=Ui.F(8.5f,FontStyle.Bold);styleBtn.Click+=(_,_)=>{using var d=new StyleDialog(ui,(Bitmap)logo.Image!);d.ShowDialog(this);Localize();};
        resizeLabel.SetBounds(0,0,440,23);resizeLabel.ForeColor=Muted;resizePanel.Controls.Add(resizeLabel);
        var radios=new[]{fitCenter,fitStretch,fitCircle,fitCrop,fitAuto,fitAsIs};
        for(int i=0;i<radios.Length;i++){radios[i].SetBounds(i*73,27,73,25);radios[i].ForeColor=Color.White;radios[i].Cursor=Cursors.Hand;resizePanel.Controls.Add(radios[i]);}
        imageFit=AppSettings.Fit;SyncFit();
        fitCenter.CheckedChanged+=(_,_)=>{if(fitCenter.Checked){imageFit=ImageFit.Center;SaveFit();}};
        fitCrop.CheckedChanged+=(_,_)=>{if(fitCrop.Checked){imageFit=ImageFit.Crop;SaveFit();}};
        fitStretch.CheckedChanged+=(_,_)=>{if(fitStretch.Checked){imageFit=ImageFit.Stretch;SaveFit();}};
        fitAsIs.CheckedChanged+=(_,_)=>{if(fitAsIs.Checked){imageFit=ImageFit.AsIs;SaveFit();}};
        fitCircle.CheckedChanged+=(_,_)=>{if(fitCircle.Checked){imageFit=ImageFit.Circle;SaveFit();}};
        fitAuto.CheckedChanged+=(_,_)=>{if(fitAuto.Checked){imageFit=ImageFit.Auto;SaveFit();}};
        ButtonBase(batchExport,"",new Rectangle(20,434,280,34),Card);batchExport.Click+=async(_,_)=>await ExportImageFolder();
        ButtonBase(openIcons,"",new Rectangle(20,470,280,30),Card);openIcons.Visible=false;openIcons.Click+=(_,_)=>OpenExportFolder();
        ButtonBase(restartExplorer,"",new Rectangle(20,514,280,34),Card);restartExplorer.Click+=async(_,_)=>await RestartExplorer();
        ButtonBase(refreshIcons,"",new Rectangle(20,474,280,34),Card);refreshIcons.Click+=async(_,_)=>await Work(async()=>{bool ran=await ShellRefresh.Run();SetStatus(ran?"Icon refresh requested. Explorer stays open.":"Shell notified. Windows cache utility is unavailable.",ran?"تم طلب تحديث الأيقونات بدون إغلاق المجلدات.":"تم تنبيه الواجهة. أداة كاش ويندوز غير متاحة.");});
        progress.Style=ProgressBarStyle.Marquee;progress.Visible=false;Controls.Add(progress);
        status.ForeColor=Muted;status.AutoEllipsis=true;Controls.Add(status);
        Controls.Add(storeMark);storeMark.Click+=(_,_)=>OpenUrl("https://www.iconarchive.com/");
        Link(store,"icon store",new Rectangle(52,565,150,23),"https://www.iconarchive.com/");
        update.Visible=false;update.AutoEllipsis=true;update.LinkColor=Gold;update.ActiveLinkColor=Color.White;update.VisitedLinkColor=Gold;update.Cursor=Cursors.Hand;
        update.LinkClicked+=async(_,_)=>await DoUpdate();Controls.Add(update);
        feedbackTimer.Tick+=(_,_)=>{feedbackTimer.Stop();SetStatus("Ready. Your original images stay unchanged.","جاهز. ملفات الصور الأصلية مش هتتغير.");};
        FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
        Localize();
    }
    public static void DrawClose(Graphics g,Rectangle r,Color c){using var p=new Pen(c,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round};float cx=r.Width/2f,cy=r.Height/2f,d=5.5f;g.DrawLine(p,cx-d,cy-d,cx+d,cy+d);g.DrawLine(p,cx-d,cy+d,cx+d,cy-d);}
    public static void DrawMinimize(Graphics g,Rectangle r,Color c){using var p=new Pen(c,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round};float cx=r.Width/2f,cy=r.Height/2f;g.DrawLine(p,cx-5.5f,cy,cx+5.5f,cy);}
    static void DrawGear(Graphics g,Rectangle r,Color color)
    {
        float cx=r.Width/2f,cy=r.Height/2f,ro=Math.Min(r.Width,r.Height)*0.36f,ri=ro*0.74f;int teeth=8;
        var pts=new List<PointF>();
        for(int i=0;i<teeth;i++)
        {
            double a=i*2*Math.PI/teeth,w=Math.PI/teeth*0.42,w2=Math.PI/teeth*0.75;
            foreach(var (ang,rad) in new[]{(a-w2,ri),(a-w,ro),(a+w,ro),(a+w2,ri)})pts.Add(new PointF(cx+(float)(Math.Cos(ang)*rad),cy+(float)(Math.Sin(ang)*rad)));
        }
        float hr=ri*0.45f;
        using var path=new GraphicsPath(FillMode.Alternate);path.AddPolygon(pts.ToArray());path.AddEllipse(cx-hr,cy-hr,hr*2,hr*2);
        using var brush=new SolidBrush(color);g.FillPath(brush,path);
    }
    void ButtonBase(Button b,string text,Rectangle bounds,Color color)
    {
        b.Text=text;b.Bounds=bounds;b.BackColor=color;b.ForeColor=Color.White;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.Cursor=Cursors.Hand;b.Font=Ui.F(9,FontStyle.Bold);b.UseVisualStyleBackColor=false;Controls.Add(b);
        b.Resize+=(_,_)=>Ui.Round(b,9);Ui.Round(b,9);
        baseColors[b]=color;b.MouseEnter+=(_,_)=>{if(baseColors.TryGetValue(b,out var normal))AnimateHover(b,Blend(normal,light?Color.Black:Color.White,light?.07:.10));};
        b.MouseLeave+=(_,_)=>{if(baseColors.TryGetValue(b,out var normal))AnimateHover(b,normal);};
        b.MouseDown+=(_,_)=>{if(baseColors.TryGetValue(b,out var normal)){b.BackColor=Blend(normal,Color.Black,.28);hoverTargets.Remove(b);}};
        b.MouseUp+=(_,_)=>{if(baseColors.TryGetValue(b,out var normal)&&b.ClientRectangle.Contains(b.PointToClient(Cursor.Position)))AnimateHover(b,Blend(normal,light?Color.Black:Color.White,light?.07:.10));};
    }
    static Color Blend(Color a,Color b,double p)=>Ui.Blend(a,b,p);
    readonly System.Windows.Forms.Timer fadeTimer=new(){Interval=16};
    void FadeIn(){if(!Ui.Anim)return;Opacity=0;fadeTimer.Tick+=(_,_)=>{Opacity=Math.Min(1,Opacity+.14);if(Opacity>=1)fadeTimer.Stop();};fadeTimer.Start();}
    // Slide-in for the content when a tab is opened or the app starts: short, eased, staggered, and skipped when Windows animations are off.
    readonly System.Windows.Forms.Timer revealTimer=new(){Interval=16};readonly List<(Control c,int top,int delay)> reveals=new();DateTime revealStart;
    public void Reveal()
    {
        revealTimer.Stop();foreach(var r in reveals)r.c.Top=r.top;reveals.Clear();
        if(!Ui.Anim||!loaded)return;
        int i=0;foreach(Control c in new Control[]{drop,coverMedia,coverPic,batchTile,coverInfo,batchNote,resizePanel,browse,embedBtn,resetTile,exportTile,batchExport,refreshIcons,restartExplorer}){if(!c.Visible)continue;reveals.Add((c,c.Top,i*28));c.Top+=L(18);i++;}
        revealStart=DateTime.Now;revealTimer.Start();
    }
    void TickReveal()
    {
        double ms=(DateTime.Now-revealStart).TotalMilliseconds;bool done=true;
        foreach(var r in reveals){double t=Math.Clamp((ms-r.delay)/260.0,0,1);double e=1-Math.Pow(1-t,3);r.c.Top=r.top+(int)Math.Round(L(18)*(1-e));if(t<1)done=false;}
        if(done){foreach(var r in reveals)r.c.Top=r.top;reveals.Clear();revealTimer.Stop();}
    }
    void MoveBar(Rectangle target){barTarget=target;if(!loaded||!Ui.Anim||tabBar.Width==0){tabBar.Bounds=target;barTimer.Stop();return;}barTimer.Start();}
    void TickBar(){var c=tabBar.Bounds;int dx=barTarget.X-c.X;if(Math.Abs(dx)<=2&&barTarget.Width==c.Width){tabBar.Bounds=barTarget;barTimer.Stop();return;}tabBar.Bounds=new Rectangle(c.X+(int)Math.Round(dx*.35)+Math.Sign(dx),barTarget.Y,barTarget.Width,barTarget.Height);}
    void AnimateHover(Button b,Color target){if(!Ui.Anim){b.BackColor=target;return;}hoverTargets[b]=target;hoverTimer.Start();}
    void TickHover()
    {
        foreach(var b in hoverTargets.Keys.ToArray())
        {
            Color target=hoverTargets[b],current=b.BackColor;
            if(Math.Abs(current.R-target.R)+Math.Abs(current.G-target.G)+Math.Abs(current.B-target.B)<8){b.BackColor=target;hoverTargets.Remove(b);}
            else b.BackColor=Blend(current,target,.3);
        }
        if(hoverTargets.Count==0)hoverTimer.Stop();
    }
    void ApplyTheme()
    {
        hoverTimer.Stop();hoverTargets.Clear();BackColor=Bg;ForeColor=Ink;resizePanel.BackColor=Bg;
        foreach(var label in new[]{subtitle,pathLabel,status,resizeLabel})label.ForeColor=Muted;
        title.ForeColor=Ink;
        foreach(var r in new[]{fitCenter,fitStretch,fitCircle,fitCrop,fitAuto,fitAsIs})r.ForeColor=Ink;tabBar.BackColor=Gold;resetTile.BackColor=Card;foreach(var t in new[]{coverMedia,coverPic,batchTile,exportTile}){t.BackColor=Card;t.Light=light;t.Accent=Gold;t.Invalidate();}foreach(var l in new[]{coverInfo,coverNote,batchNote})l.ForeColor=Muted;embedBtn.BackColor=Gold;embedBtn.ForeColor=light?Color.White:Color.Black;resetTile.Light=light;resetTile.Accent=light?Color.FromArgb(165,50,40):Color.FromArgb(241,163,153);resetTile.Invalidate();
        foreach(var b in new[]{choose,defaultPath,batchExport,openIcons,refreshIcons,restartExplorer,gear,contact,undo,styleBtn}){b.BackColor=Card;b.ForeColor=Ink;}undo.ForeColor=undoCount>0?Gold:Muted;
        contact.ForeColor=Gold;gear.ForeColor=Gold;
        close.BackColor=minimize.BackColor=Bg;close.ForeColor=minimize.ForeColor=Ink;
        Color on=ui.On;
        bool nm=!existing&&!audioMode&&!coverMode&&!batchMode&&!renameMode;
        create.BackColor=nm?on:Card;apply.BackColor=existing&&!video?on:Card;videoBtn.BackColor=video?on:Card;audioBtn.BackColor=audioMode?on:Card;coverBtn.BackColor=coverMode?on:Card;batchBtn.BackColor=batchMode?on:Card;renameBtn.BackColor=renameMode?on:Card;
        create.ForeColor=nm?Gold:Muted;apply.ForeColor=existing&&!video?Gold:Muted;videoBtn.ForeColor=video?Gold:Muted;audioBtn.ForeColor=audioMode?Gold:Muted;coverBtn.ForeColor=coverMode?Gold:Muted;batchBtn.ForeColor=batchMode?Gold:Muted;renameBtn.ForeColor=renameMode?Gold:Muted;
        browse.BackColor=Gold;browse.ForeColor=light?Color.White:Color.Black;
        foreach(var l in new[]{store,update}){l.LinkColor=Gold;l.VisitedLinkColor=Gold;l.ActiveLinkColor=Ink;}
        storeMark.Gold=Gold;storeMark.BackColor=Bg;storeMark.Invalidate();gear.Invalidate();
        drop.BackColor=Card;drop.ForeColor=Gold;drop.Light=light;drop.Invalidate();
        foreach(var b in baseColors.Keys.ToArray())baseColors[b]=b.BackColor;
    }
    void Link(LinkLabel l,string text,Rectangle bounds,string url)
    {
        l.Text=text;l.Bounds=bounds;l.LinkColor=Gold;l.ActiveLinkColor=Color.White;l.VisitedLinkColor=Gold;l.LinkBehavior=LinkBehavior.HoverUnderline;l.Cursor=Cursors.Hand;
        l.LinkClicked+=(_,_)=>OpenUrl(url);Controls.Add(l);
    }
    void OpenUrl(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception e){Error(e.Message);}}
    int L(int value)=>(int)Math.Round(value*(loaded?DeviceDpi/96.0:1.0));
    void P(Control c,int x,int y,int w,int h)=>c.SetBounds(L(arabic?480-x-w:x),L(y),L(w),L(h));
    protected override void OnDpiChanged(DpiChangedEventArgs e){base.OnDpiChanged(e);if(loaded)Localize();}
    protected override void OnShown(EventArgs e){base.OnShown(e);FadeIn();loaded=true;Localize();Reveal();Ui.Round(this,L(16));try{int mode=2;DwmSetWindowAttribute(Handle,20,ref mode,4);}catch{} drop.Focus();WarnReadOnly();RefreshMenuPath();UpdateCheck.CleanOld(Environment.ProcessPath??"");_=CheckUpdate();if(startVideo!=null)_=StartFromVideo();else if(startFolder!=null)_=StartFromMenu();}
    void WarnReadOnly(){if(DataDir.CanCreate())return;MsgBox.Show(this,arabic?$"المكان اللي فيه icona مقفول للكتابة، فمش هقدر أحفظ الإعدادات ولا سجل التراجع.\r\nانقل icona.exe لفولدر عادي (سطح المكتب أو Documents) وشغّله من هناك. مش هكتب حاجة على C: من ورا ضهرك.\r\n\r\n{DataDir.ExeDir}":$"icona is in a read-only folder, so it cannot save settings or the undo history.\r\nMove icona.exe to a normal folder (Desktop, Documents) and run it from there. It will not quietly write to C: instead.\r\n\r\n{DataDir.ExeDir}","icona",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void RefreshMenuPath(){try{string exe=Environment.ProcessPath??"";if(exe.Length>0&&ExplorerMenu.IsEnabled())ExplorerMenu.Enable(exe,MenuLabel());}catch{}}
    string MenuLabel()=>"icona";
    string? SetMenu(bool on)
    {
        try{if(on)ExplorerMenu.Enable(Environment.ProcessPath??"",MenuLabel());else ExplorerMenu.Disable();
            SetStatus(on?"Right-click menu added for this user.":"Right-click menu removed.",on?"تمت إضافة القائمة بالكليك يمين.":"تمت إزالة القائمة.");return null;}
        catch(Exception e){return e.Message;}
    }
    async Task OpenSettings()
    {
        if(busy)return;
        while(true)
        {
            bool menuOn=false;try{menuOn=ExplorerMenu.IsEnabled();}catch{}
            using var d=new SettingsDialog(ui,menuOn,SetMenu,CheckUpdateManual,()=>updateInfo?.version.ToString(3),AppVersion,SetFont);
            d.ShowDialog(this);
            if(d.Outcome==SettingsOutcome.Restyle)
            {
                light=d.NewLight;arabic=d.NewArabic;AppSettings.Theme=light?"light":"dark";AppSettings.Lang=arabic?"ar":"en";AppSettings.Save();
                try{if(ExplorerMenu.IsEnabled())ExplorerMenu.Enable(Environment.ProcessPath??"",MenuLabel());}catch{}
                ApplyFonts();Localize();continue;
            }
            if(d.Outcome==SettingsOutcome.Update)await DoUpdate();
            break;
        }
    }
    string? SetFont(string? file)
    {
        string? err=Fonts.Apply(file);
        if(err!=null)return err;
        AppSettings.Font=file;AppSettings.Save();return null;
    }
    void ApplyFonts()
    {
        void Walk(Control c){foreach(Control k in c.Controls){if(k!=contact){try{var o=k.Font;k.Font=Ui.F(o.Size,o.Style);}catch{}}Walk(k);}}
        try{Font=Ui.F(9);}catch{}
        Walk(this);
    }
    async Task CheckUpdate()
    {
        try
        {
            var current=Assembly.GetExecutingAssembly().GetName().Version??new Version(1,0,0);
            var result=await UpdateCheck.CheckAsync(current);if(IsDisposed||result==null)return;
            updateInfo=result;update.Tag=result.version.ToString(3);update.Visible=true;Localize();
        }
        catch{}
    }
    async Task<string> CheckUpdateManual()
    {
        try
        {
            var current=Assembly.GetExecutingAssembly().GetName().Version??new Version(1,0,0);
            var result=await UpdateCheck.QueryAsync(current);
            if(result==null){updateInfo=null;update.Visible=false;return arabic?"أنت بتستخدم أحدث إصدار.":"You are using the latest version.";}
            updateInfo=result;update.Tag=result.version.ToString(3);update.Visible=true;if(!IsDisposed)Localize();
            return arabic?"فيه تحديث جديد. اضغط الزر اللي تحت.":"An update is available. Use the button below.";
        }
        catch{return arabic?"تعذر التحقق. راجع الإنترنت وحاول تاني.":"Could not check. Check your internet and try again.";}
    }
    async Task DoUpdate()
    {
        var info=updateInfo;if(busy||info==null)return;string exe=Environment.ProcessPath??"";
        if(!UpdateCheck.CanSelfUpdate(info)||exe.Length==0||!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
        {OpenUrl(info.url);return;}
        if(MsgBox.Show(this,arabic?$"تحديث icona إلى {info.version.ToString(3)} دلوقتي؟ هنحمّل الملف من GitHub ونتأكد منه قبل الاستبدال، وبعدها البرنامج هيفتح تاني.":$"Update to {info.version.ToString(3)} now? The file is downloaded from GitHub and verified before it replaces this program, then the app restarts.",arabic?"تحديث":"Update",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        bool ok=false;
        await Work(async()=>
        {
            SetStatus("Downloading update...","جاري تحميل التحديث...");
            string file=await UpdateCheck.DownloadVerifiedAsync(info,exe);
            UpdateCheck.Swap(exe,file);ok=true;
        });
        if(ok){try{Process.Start(new ProcessStartInfo(exe){UseShellExecute=true});Close();}catch(Exception e){Error(e.Message);}}
    }
    async Task StartFromVideo(){SetMode(true,true);await VideoFlow(startVideo!);Close();}
    async Task StartFromMenu()
    {
        await FolderFlow(startFolder!);
        Close();
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Ui.Round(this,L(16));}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);using var pen=new Pen(ui.Edge,2f);e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);}
    void DragWindow(object? s,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}}
    void SetMode(bool value,bool vid=false){if(busy)return;existing=value;video=vid;audioMode=false;coverMode=false;batchMode=false;renameMode=false;pendingIcon=null;Localize();Reveal();}
    void SetAudio(){if(busy)return;existing=false;video=false;audioMode=true;coverMode=false;batchMode=false;renameMode=false;renameMode=false;pendingIcon=null;Localize();Reveal();}
    void SetCover(){if(busy)return;existing=false;video=false;audioMode=false;coverMode=true;batchMode=false;renameMode=false;pendingIcon=null;Localize();Reveal();}
    void SetRename(){if(busy)return;existing=false;video=false;audioMode=false;coverMode=false;batchMode=false;renameMode=true;pendingIcon=null;Localize();Reveal();}
    void SetBatch(){if(busy)return;existing=false;video=false;audioMode=false;coverMode=false;batchMode=true;renameMode=false;pendingIcon=null;Localize();Reveal();}
    void SaveFit(){if(AppSettings.Fit==imageFit)return;AppSettings.Fit=imageFit;AppSettings.Save();}
    void SyncFit()
    {
        var r=imageFit switch{ImageFit.Center=>fitCenter,ImageFit.Crop=>fitCrop,ImageFit.AsIs=>fitAsIs,ImageFit.Circle=>fitCircle,ImageFit.Auto=>fitAuto,_=>fitStretch};r.Checked=true;
    }
    void Localize()
    {
        var rtl=ui.Rtl;
        foreach(var c in new Control[]{title,subtitle,create,apply,videoBtn,audioBtn,coverBtn,batchBtn,coverInfo,coverNote,batchNote,drop,browse,resetTile,status,batchExport,openIcons,refreshIcons,restartExplorer,store,choose,defaultPath})c.RightToLeft=rtl;
        title.Text="icona";subtitle.Text=arabic?"أيقونة صغيرة. ترتيب أحلى.":"Small icons. A tidier space.";
        title.TextAlign=subtitle.TextAlign=ContentAlignment.MiddleLeft;
        P(logo,20,14,48,48);P(title,76,14,175,28);P(subtitle,76,46,185,21);P(undo,267,20,38,30);undo.AccessibleName=arabic?"تراجع":"Undo";
        P(close,435,20,28,30);P(minimize,401,20,28,30);P(contact,355,20,38,30);P(gear,311,20,38,30);
        gear.AccessibleName=arabic?"الإعدادات":"Settings";contact.AccessibleName=arabic?"التواصل":"Contact";
        create.Text=arabic?"جديد":"New";apply.Text=arabic?"موجود":"Existing";videoBtn.Text=arabic?"فيديو":"Video";audioBtn.Text=arabic?"أغنية":"Audio";coverBtn.Text=arabic?"غلاف":"Cover";batchBtn.Text=arabic?"دفعة":"Batch";
        renameBtn.Text=arabic?"أسماء":"Rename";renameBtn.RightToLeft=rtl;var tabs=new[]{create,apply,videoBtn,audioBtn,coverBtn,batchBtn,renameBtn};for(int i=0;i<7;i++){P(tabs[i],20+i*64,86,60,34);tabs[i].Font=Ui.F(7.5f,FontStyle.Bold);}
        P(drop,20,133,440,139);drop.Visible=!coverMode&&!batchMode&&!renameMode;var act=renameMode?renameBtn:batchMode?batchBtn:coverMode?coverBtn:audioMode?audioBtn:video?videoBtn:existing?apply:create;MoveBar(new Rectangle(act.Left,L(123),act.Width,L(3)));
        drop.Arabic=arabic;
        bool fresh=existing&&pendingIcon==null;
        drop.Headline=audioMode?(arabic?"اسحب الأغنية هنا":"Drop a song here"):existing&&pendingIcon!=null?(video?(arabic?"دلوقتي اسحب الفيديو هنا":"Now drop your video here"):(arabic?"دلوقتي اسحب المجلد هنا":"Now drop your folder here")):fresh?(video?(arabic?"اسحب الفيديو هنا":"Drop a video here"):(arabic?"اسحب المجلد هنا":"Drop a folder here")):(arabic?"اسحب الأيقونات هنا":"Drop your icons here");
        drop.Description=audioMode?"MP3  •  M4A  •  FLAC  •  OGG  •  OPUS  •  WMA":existing&&pendingIcon!=null?Path.GetFileName(pendingIcon):fresh?(video?(arabic?"أو اضغط لاختيار فيديو":"or click to choose a video"):(arabic?"أو اضغط لاختيار مجلد":"or click to choose a folder")):(arabic?"أو اضغط لاختيار ملف  •  ICO / PNG / JPG / WEBP / EXE / DLL":"or click to browse  •  ICO / PNG / JPG / WEBP / EXE / DLL");
        drop.Caption=audioMode?(arabic?"الغلاف والبيانات والكلمات بتتحفظ جوه ملف الأغنية":"Cover, details and lyrics are saved inside the song file"):fresh?(arabic?"هتظهر نافذة تختار منها صورة الأيقونة":"A window opens to pick the icon image"):existing?(arabic?"الأيقونة جاهزة، اختار الهدف":"Icon ready, now pick the target"):(arabic?"كل أيقونة تتحول لمجلد جنبها":"One new folder per icon, next to it");drop.Invalidate();
        P(resizePanel,20,batchMode?376:280,440,64);resizePanel.RightToLeft=rtl;resizePanel.Visible=!audioMode&&!coverMode&&!renameMode;
        resizeLabel.Text=arabic?"لو الصورة مش مربعة:":"If the source image is not squared:";resizeLabel.RightToLeft=rtl;resizeLabel.SetBounds(L(arabic?110:0),0,L(330),L(23));styleBtn.Text=(arabic?"تنسيق":"Style")+(IconStyle.IsDefault?"":" •");styleBtn.RightToLeft=rtl;styleBtn.SetBounds(L(arabic?0:340),0,L(100),L(24));
        fitCircle.Text=arabic?"دائرة":"Circle";fitCenter.Text=arabic?"توسيط":"Center";fitCrop.Text=arabic?"قص":"Crop";fitStretch.Text=arabic?"تمديد":"Stretch";fitAsIs.Text=arabic?"كما هي":"As is";fitAuto.Text=arabic?"تلقائي":"Auto";
        var fr=new[]{fitCenter,fitStretch,fitCircle,fitCrop,fitAuto,fitAsIs};
        for(int i=0;i<6;i++){fr[i].RightToLeft=rtl;fr[i].SetBounds(L(arabic?(5-i)*73:i*73),L(27),L(73),L(25));}
        // path row
        choose.Text=arabic?"تغيير المسار":"Change path";choose.Enabled=!existing&&!audioMode&&!busy;choose.Visible=!existing&&!audioMode&&!coverMode&&!batchMode&&!renameMode;
        defaultPath.Text=arabic?"الافتراضي":"Default";defaultPath.Visible=!existing&&!audioMode&&!coverMode&&!batchMode&&!renameMode&&outputOverride!=null;defaultPath.Enabled=!busy;
        pathLabel.Text=audioMode?(arabic?"بيتعدل ملف الأغنية نفسه (بعد التأكد من الحفظ)":"Edits the song file itself (checked before it replaces the original)"):video?(AppSettings.Invisible?(arabic?"الفيديو هيتنقل (مش هيتنسخ) جوه فولدر جديد من غير اسم":"The video is moved, not copied, into a new folder with no visible name"):(arabic?"الفيديو هيتنقل (مش هيتنسخ) جوه فولدر جديد باسمه":"The video is moved, not copied, into a new folder named after it")):existing?(arabic?"ملفات المجلد الحالية تفضل زي ما هي":"Your existing files stay where they are"):(outputOverride??(arabic?"بيتحفظ جنب ملف الأيقونة (الافتراضي)":"Saved next to the icon file (default)"));
        P(choose,354,349,106,28);P(defaultPath,262,349,86,28);
        pathLabel.Visible=!coverMode&&!batchMode&&!renameMode;P(pathLabel,20,352,existing||audioMode?440:(outputOverride!=null?236:326),22);
        pathLabel.RightToLeft=existing||audioMode||outputOverride==null?rtl:RightToLeft.No;pathLabel.TextAlign=ContentAlignment.MiddleLeft;
        browse.Text=batchMode?(arabic?"اختيار فولدرات":"Choose folders"):audioMode?(arabic?"اختيار أغنية":"Choose song"):existing?(video?(arabic?"اختيار الفيديو":"Choose video"):(arabic?"اختيار المجلد":"Choose folder")):(arabic?"اختيار أيقونات":"Choose icons");
        resetTile.Headline=arabic?"اسحب فولدر لإزالة أيقونته":"Drop folders to remove their icon";resetTile.Arabic=arabic;resetTile.Visible=!audioMode&&!coverMode&&!batchMode&&!renameMode;exportTile.Visible=resetTile.Visible;browse.Visible=!coverMode&&!renameMode;
        int lw=audioMode?440:280;
        P(browse,20,batchMode?452:390,batchMode?440:lw,36);P(resetTile,320,390,140,104);P(exportTile,320,502,140,46);exportTile.Headline=arabic?"احفظ الأيقونة كصورة PNG":"Save folder icon as PNG";exportTile.Arabic=arabic;resetTile.Hint="";
        batchExport.Text=arabic?"تحويل فولدر صور لأيقونات":"Folder to ICO";refreshIcons.Text=arabic?"تحديث الأيقونات":"Refresh icons";restartExplorer.Text=arabic?"إعادة تشغيل مستكشف ويندوز":"Restart Windows Explorer";
        bool oi=lastExportDir!=null&&Directory.Exists(lastExportDir);int rh=oi?30:34,rs=oi?34:40;P(batchExport,20,430+(oi?0:4),lw,rh);P(openIcons,20,430+rs,lw,rh);P(refreshIcons,20,430+(oi?2:1)*rs+(oi?0:4),lw,rh);P(restartExplorer,20,430+(oi?3:2)*rs+(oi?0:4),lw,rh);openIcons.Text=arabic?"فتح فولدر الأيقونات":"Open icons folder";foreach(var b in new Control[]{batchExport,refreshIcons,restartExplorer})b.Visible=!coverMode&&!batchMode&&!renameMode;openIcons.Visible=oi&&!coverMode&&!batchMode&&!renameMode;
        LocalizeNew();
        P(progress,20,560,440,3);P(status,20,568,440,21);
        P(storeMark,20,606,26,26);store.Text="icon store";P(store,54,608,150,23);
        if(update.Visible){update.Text=(arabic?"تحديث جديد متاح: ":"Update available: v")+update.Tag+(arabic?"  (اضغط للتحميل)":" (click to download)");update.RightToLeft=rtl;P(update,20,638,440,23);}
        status.Text=arabic?statusAr:statusEn;status.TextAlign=ContentAlignment.MiddleLeft;ApplyTheme();
    }
    // ---------- undo ----------
    string ResetTail()=>AppSettings.PermanentDelete?(arabic?"مسح نهائي: ملف الأيقونة هيتمسح من غير سلة المحذوفات ومفيش صورة هتتحفظ. تقدر ترجّعه بالسهم فوق طول ما البرنامج متاح.":"Permanent delete is ON: the icon file is deleted for good (no Recycle Bin, no picture kept). The undo arrow at the top can still restore it."):(arabic?"الأيقونة هتتحفظ جوه المجلد كصورة عادية (folder-icon.png) وملف الأيقونة هيروح سلة المحذوفات. ملفاتك وإعدادات المجلد الأخرى (زي الاسم) بتفضل زي ما هي.":"The icon is kept as a normal picture inside the folder (folder-icon.png), and the .ico file goes to the Recycle Bin. Your files and other folder settings (like a localized name) stay.");
    void RefreshUndo(){undoCount=UndoLog.Count;if(UndoLog.LastError!=null){var m=UndoLog.LastError;UndoLog.LastError=null;if(IsHandleCreated)BeginInvoke(()=>MsgBox.Show(this,(arabic?"تنبيه: سجل التراجع فيه مشكلة.\r\n":"Warning: undo history problem.\r\n")+m,"icona",MessageBoxButtons.OK,MessageBoxIcon.Warning));}undo.ForeColor=undoCount>0?Gold:Muted;undo.Enabled=!busy&&undoCount>0;undo.Invalidate();}
    async Task UndoClick()
    {
        if(busy)return;var last=UndoLog.Last;if(last==null){RefreshUndo();return;}
        if(MsgBox.Show(this,(arabic?"التراجع عن آخر تغيير؟\r\n":"Undo the last change?\r\n")+last.Label+"  ("+last.At.ToString("HH:mm")+")",arabic?"تراجع":"Undo",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        (int done,List<string> problems,string label)? res=null;
        await Work(async()=>{res=await Task.Run(()=>UndoLog.UndoLast());RefreshUndo();SetStatus("Undone: "+res?.label,"تم التراجع: "+res?.label);
            if(res?.problems.Count>0)MsgBox.Show(this,string.Join("\r\n",res.Value.problems.Take(10)),arabic?"مش كله اتراجع":"Not everything was undone",MessageBoxButtons.OK,MessageBoxIcon.Warning);});
    }
    // ---------- save folder icon as PNG ----------
    async Task ExportPngPick()
    {
        if(busy)return;using var dlg=new FolderBrowserDialog{Description=arabic?"اختار الفولدرات اللي عايز تحفظ أيقوناتها كـ PNG":"Choose folders whose icon you want as PNG",UseDescriptionForTitle=true,Multiselect=true};
        if(dlg.ShowDialog(this)==DialogResult.OK)await ExportPng(dlg.SelectedPaths);
    }
    async Task ExportPng(string[] input)
    {
        if(busy)return;var folders=input.Where(Directory.Exists).ToArray();if(folders.Length==0){Error(arabic?"اسحب مجلدات بس.":"Drop folders only.");return;}
        string? single=null,dest="";
        if(folders.Length==1)
        {
            using var sf=new SaveFileDialog{Filter="PNG|*.png",FileName=BatchFolders.Short(folders[0])+"-icon.png",Title=arabic?"حفظ الأيقونة كصورة":"Save icon as picture",OverwritePrompt=true};
            if(sf.ShowDialog(this)!=DialogResult.OK)return;single=sf.FileName;dest=Path.GetDirectoryName(single)!;
        }
        else{using var fb=new FolderBrowserDialog{Description=arabic?"مكان حفظ الصور":"Where to save the pictures",UseDescriptionForTitle=true};if(fb.ShowDialog(this)!=DialogResult.OK)return;dest=fb.SelectedPath;}
        await Work(async()=>
        {
            var r=await Task.Run(()=>BatchFolders.ExportPng(folders,single,dest));
            SetStatus($"Saved {r.saved.Count} PNG file(s).",$"تم حفظ {r.saved.Count} صورة PNG.");
            if(r.problems.Count>0)MsgBox.Show(this,string.Join("\r\n",r.problems.Take(10)),arabic?"مش كله اتحفظ":"Not everything was saved",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        });
    }
    // ---------- batch ----------
    async Task BatchPick()
    {
        if(busy)return;using var dlg=new FolderBrowserDialog{Description=arabic?"اختار الفولدرات (كل فولدر بياخد أيقونته من صورة جواه)":"Choose folders (each takes its icon from a picture inside)",UseDescriptionForTitle=true,Multiselect=true};
        if(dlg.ShowDialog(this)==DialogResult.OK)await BatchRun(dlg.SelectedPaths);
    }
    async Task BatchRun(string[] input)
    {
        if(busy)return;var folders=input.Where(Directory.Exists).ToArray();if(folders.Length==0){Error(arabic?"اسحب مجلدات بس.":"Drop folders only.");return;}
        var plan=BatchFolders.Plan(folders);
        if(plan.withImage==0){MsgBox.Show(this,(arabic?"مفيش صورة جوه أي فولدر من دول:\r\n":"No folder has a picture inside:\r\n")+string.Join("\r\n",plan.without.Take(8)),"icona",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
        string msg=arabic?$"تطبيق أيقونة على {plan.withImage} فولدر من الصورة اللي جواه؟":$"Apply an icon to {plan.withImage} folder(s) from the picture inside each?";
        if(plan.without.Count>0)msg+="\r\n\r\n"+(arabic?$"{plan.without.Count} فولدر مفيهوش صورة وهيتخطى:\r\n":$"{plan.without.Count} folder(s) have no picture and will be skipped:\r\n")+string.Join("\r\n",plan.without.Take(6))+(plan.without.Count>6?"\r\n+"+(plan.without.Count-6):"");
        if(MsgBox.Show(this,msg,arabic?"دفعة":"Batch",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        var fit=imageFit;
        await Work(async()=>
        {
            var r=await Task.Run(()=>BatchFolders.Run(folders,fit));
            if(r.Undo.Count>0)UndoLog.Add($"Batch icons ({r.Undo.Count} folders)",r.Undo);RefreshUndo();
            SetStatus($"Batch done: {r.Applied.Count} changed, {r.Skipped.Count} skipped, {r.Errors.Count} failed.",$"خلصت الدفعة: {r.Applied.Count} اتغير، {r.Skipped.Count} اتخطى، {r.Errors.Count} فشل.");
            if(r.Errors.Count>0||r.Skipped.Count>0)MsgBox.Show(this,(r.Skipped.Count>0?(arabic?"من غير صورة (اتخطت):\r\n":"No picture (skipped):\r\n")+string.Join("\r\n",r.Skipped.Take(8))+"\r\n\r\n":"")+(r.Errors.Count>0?(arabic?"فشلت:\r\n":"Failed:\r\n")+string.Join("\r\n",r.Errors.Take(8)):""),arabic?"ملخص الدفعة":"Batch summary",MessageBoxButtons.OK,r.Errors.Count>0?MessageBoxIcon.Warning:MessageBoxIcon.Information);
        });
    }
    // ---------- cover art ----------
    void PickCoverMedia(){if(busy)return;using var d=new OpenFileDialog{Filter=CoverArt.Filter,Title=arabic?"اختار فيديو أو أغنية":"Choose a video or song"};if(d.ShowDialog(this)==DialogResult.OK)SetCoverMedia(d.FileName);}
    void PickCoverPic(){if(busy)return;using var d=new OpenFileDialog{Filter="Icons & images|*.ico;*.png;*.jpg;*.jpeg;*.webp;*.exe;*.dll",Title=arabic?"اختار صورة الغلاف":"Choose cover picture"};if(d.ShowDialog(this)==DialogResult.OK)SetCoverPic(d.FileName);}
    async Task CoverDrop(string[] paths){if(paths.Length!=1||!File.Exists(paths[0]))return;if(CoverArt.IsMedia(paths[0]))SetCoverMedia(paths[0]);else if(CoverArt.IsImage(paths[0]))SetCoverPic(paths[0]);await Task.CompletedTask;}
    void SetCoverMedia(string path)
    {
        coverMediaPath=path;coverOldBmp?.Dispose();coverOldBmp=null;
        try{var old=CoverArt.Read(path);if(old!=null){using var ms=new MemoryStream(old.Data);using var im=Image.FromStream(ms);coverOldBmp=new Bitmap(im);}}catch{}
        UpdateCoverUi();
    }
    void SetCoverPic(string path)
    {
        try{var ci=CoverArt.PrepareImage(path);using var ms=new MemoryStream(ci.Data);using var im=Image.FromStream(ms);var bmp=new Bitmap(im);coverPicBmp?.Dispose();coverPicBmp=bmp;coverImage=ci;coverPicPath=path;}
        catch(Exception e){Error(e.Message);return;}
        UpdateCoverUi();
    }
    void UpdateCoverUi()
    {
        coverMedia.Picture=coverOldBmp;coverPic.Picture=coverPicBmp;
        coverMedia.Headline=coverMediaPath==null?(arabic?"اسحب الفيديو أو الأغنية":"Drop a video or song"):Path.GetFileName(coverMediaPath);
        coverMedia.Hint=coverMediaPath==null?(arabic?"أو اضغط للاختيار":"or click to choose"):"";
        coverPic.Headline=coverPicPath==null?(arabic?"اسحب صورة الغلاف":"Drop the cover picture"):Path.GetFileName(coverPicPath);coverPic.Hint=coverPicPath==null?(arabic?"أو اضغط للاختيار":"or click to choose"):"";
        coverMedia.Invalidate();coverPic.Invalidate();
        string a=coverMediaPath==null?(arabic?"الملف: لسه":"File: not chosen yet"):(arabic?"الملف: ":"File: ")+Path.GetFileName(coverMediaPath)+(CoverArt.IsVideo(coverMediaPath)?"":"")+"  •  "+(coverOldBmp!=null?(arabic?"فيه غلاف حالي (ظاهر فوق)":"has a cover now (shown above)"):(arabic?"مفيهوش غلاف":"no cover yet"));
        string b=coverPicPath==null?(arabic?"الصورة: لسه":"Picture: not chosen yet"):(arabic?"الصورة: ":"Picture: ")+Path.GetFileName(coverPicPath);
        coverInfo.Text=a+"\r\n"+b;embedBtn.Enabled=!busy&&coverMediaPath!=null&&coverImage!=null;
    }
    async Task EmbedCover()
    {
        if(busy||coverMediaPath==null||coverImage==null)return;string file=coverMediaPath;var img=coverImage;
        if(!File.Exists(file)){Error(arabic?"الملف مش موجود.":"The file no longer exists.");return;}
        if(MsgBox.Show(this,arabic?$"الغلاف هيتحط جوه الملف نفسه:\r\n{Path.GetFileName(file)}\r\n\r\nبنعمل نسخة جنبه ونتأكد منها وبعدين بس بتستبدل الأصلي. لو حصل أي خطأ الأصلي بيفضل زي ما هو. نكمل؟":$"The cover goes inside the file itself:\r\n{Path.GetFileName(file)}\r\n\r\nA copy is made beside it and checked, and only then replaces the original. If anything fails the original stays exactly as it was. Continue?",arabic?"غلاف":"Cover art",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        await Work(async()=>
        {
            await Task.Run(()=>CoverArt.Embed(file,img));
            SetStatus("Cover saved inside: "+Path.GetFileName(file),"الغلاف اتحفظ جوه: "+Path.GetFileName(file));
            SetCoverMedia(file);
        });
    }
    void LocalizeNew()
    {
        bool c=coverMode,b=batchMode;
        foreach(var t in new[]{coverMedia,coverPic,batchTile,exportTile})t.Arabic=arabic;
        coverMedia.Visible=coverPic.Visible=coverInfo.Visible=coverNote.Visible=embedBtn.Visible=c;batchTile.Visible=batchNote.Visible=b;
        P(coverMedia,20,133,214,146);P(coverPic,246,133,214,146);P(coverInfo,20,286,440,42);P(embedBtn,20,336,440,38);P(coverNote,20,384,440,150);
        embedBtn.Text=arabic?"حط الغلاف جوه الملف":"Embed cover";UpdateCoverUi();
        coverNote.Text=arabic?"فيديو: MP4 وM4V وMOV وة3GP وMKV وWebM وWMV\r\nأغاني: MP3 وM4A وFLAC وOGG وOPUS وWMA وWAV وAAC وMKA\r\nAVI وFLV ملهمش معيار غلاف.\r\nالملف بيتعدل مكانه بأمان. ظهور الصورة المصغرة في الإكسبلورر بيعتمد على ويندوز والصيغة.":"Video: MP4, M4V, MOV, 3GP, MKV, WebM, WMV\nSongs: MP3, M4A, FLAC, OGG, OPUS, WMA, WAV, AAC, MKA\nAVI and FLV have no cover standard.\nThe file is edited in place, safely. Whether Explorer shows the thumbnail depends on Windows and the format.";
        coverNote.Text=coverNote.Text.Replace("وة3GP","و3GP");
        P(batchTile,155,133,170,170);batchTile.Headline=arabic?"اسحب الفولدرات هنا":"Drop folders here";batchTile.Hint=arabic?"أو اضغط للاختيار":"or click to choose";
        P(batchNote,20,310,440,62);
        batchNote.Text=arabic?"كل فولدر بياخد أيقونته من صورة جواه: اللي اسمها cover لو موجودة، وإلا أول صورة بالترتيب. الفولدرات اللي مفيهاش صورة بتتخطى وبتتعرض في الآخر، ومشكلة في فولدر مش بتوقف الباقي. تقدر تتراجع بالسهم فوق.":"Each folder takes its icon from a picture inside it: the one named cover if there is one, otherwise the first picture by name. Folders with no picture are skipped and listed at the end, and a problem in one folder never stops the others. You can undo with the arrow at the top.";
        renamePanel.Visible=renameMode;renamePanel.Busy=busy;P(renamePanel,20,128,440,536);{int key=(arabic?1:0)+(light?2:0);if(renameMode&&key!=renameKey){renameKey=key;renamePanel.Rebuild();}}
        undo.Enabled=!busy&&undoCount>0;
    }
    // A drop is only recorded here. The work (dialogs, confirmations) starts after the drag has ended, so Explorer lets go of the files at once.
    public void Deferred(Func<Task> work){if(IsHandleCreated)BeginInvoke(async()=>{try{await work();}catch(Exception ex){Error(ex.Message);}});}
    static string[] Paths(DragEventArgs e)=>e.Data?.GetData(DataFormats.FileDrop) as string[] ?? [];
    void DragIn(object? sender,DragEventArgs e)
    {
        if(busy)return;var p=Paths(e);
        if(!audioMode&&p.Length==1&&File.Exists(p[0])&&AudioTags.IsSupported(p[0])){e.Effect=DragDropEffects.Copy;drop.Hover=true;return;}
        if(audioMode){bool ok=p.Length==1&&File.Exists(p[0])&&AudioTags.IsSupported(p[0]);e.Effect=ok?DragDropEffects.Copy:DragDropEffects.None;drop.Hover=ok;return;}
        bool okay;
        if(!existing)okay=p.Length>0&&(p.Any(ImageConverter.IsSupported)||(p.Length==1&&Directory.Exists(p[0])));
        else if(p.Length!=1)okay=false;
        else if(video)okay=File.Exists(p[0])&&(VideoFolder.IsSupported(p[0])||(pendingIcon==null&&ImageConverter.IsSupported(p[0])));
        else okay=Directory.Exists(p[0])||(File.Exists(p[0])&&ImageConverter.IsSupported(p[0]));
        e.Effect=okay?DragDropEffects.Copy:DragDropEffects.None;drop.Hover=okay;
    }
    async Task Pick()
    {
        if(busy)return;
        if(audioMode){using var ad=new OpenFileDialog{Filter=AudioTags.Filter,Title=arabic?"اختار الأغنية":"Choose song"};if(ad.ShowDialog(this)==DialogResult.OK)AudioFlow(ad.FileName);return;}
        if(video&&pendingIcon!=null)
        {
            using var vd=new OpenFileDialog{Filter=VideoFolder.Filter,Title=arabic?"اختار الفيديو":"Choose video"};
            if(vd.ShowDialog(this)==DialogResult.OK)await ApplyVideo(vd.FileName);return;
        }
        if(video)
        {
            using var vd=new OpenFileDialog{Filter=VideoFolder.Filter,Title=arabic?"اختار الفيديو":"Choose video"};
            if(vd.ShowDialog(this)==DialogResult.OK)await VideoFlow(vd.FileName);return;
        }
        if(existing)
        {
            using var folder=new FolderBrowserDialog{Description=arabic?"اختار المجلد المطلوب":"Choose existing folder",UseDescriptionForTitle=true};
            if(folder.ShowDialog(this)==DialogResult.OK){if(pendingIcon!=null)await ApplyExisting(folder.SelectedPath);else await FolderFlow(folder.SelectedPath);}return;
        }
        using var dialog=new OpenFileDialog{Filter="Icons & images|*.ico;*.png;*.jpg;*.jpeg;*.webp;*.exe;*.dll",Multiselect=!existing,Title=video?(arabic?"اختيار صورة الغلاف":"Choose cover image"):(arabic?"اختيار الأيقونات":"Choose icons")};
        if(dialog.ShowDialog(this)==DialogResult.OK)await HandlePaths(dialog.FileNames);
    }
    async Task HandlePaths(string[] paths)
    {
        if(busy||paths.Length==0)return;
        if(!audioMode&&paths.Length==1&&File.Exists(paths[0])&&AudioTags.IsSupported(paths[0]))SetAudio();
        if(audioMode){if(paths.Length!=1||!File.Exists(paths[0])||!AudioTags.IsSupported(paths[0])){Error(arabic?"اسحب أغنية واحدة بصيغة مدعومة.":"Drop one supported song file.");return;}AudioFlow(paths[0]);return;}
        if(!existing&&paths.Length==1&&Directory.Exists(paths[0])){await FolderFlow(paths[0]);return;}
        if(existing)
        {
            if(paths.Length!=1){Error(arabic?"اختار أيقونة واحدة ومجلد واحد في الوضع ده.":"Choose one icon and one folder in this mode.");return;}
            string p0=paths[0];
            if(video){if(File.Exists(p0)&&VideoFolder.IsSupported(p0)){if(pendingIcon!=null)await ApplyVideo(p0);else await VideoFlow(p0);return;}}
            else if(Directory.Exists(p0)){if(pendingIcon!=null)await ApplyExisting(p0);else await FolderFlow(p0);return;}
            if(!File.Exists(p0)||!ImageConverter.IsSupported(p0)){Error(arabic?"الصيغة غير مدعومة.":"Unsupported file format.");return;}
            pendingIcon=p0;Localize();if(video)SetStatus("Image selected. Drop or choose the video.","الصورة جاهزة. اسحب الفيديو أو اختاره بالزر.");else SetStatus("Icon selected. Drop or choose the target folder.","الأيقونة جاهزة. اسحب المجلد أو اختاره بالزر.");return;
        }
        var valid=paths.Where(p=>File.Exists(p)&&ImageConverter.IsSupported(p)).ToArray();
        var errors0=paths.Where(p=>!valid.Contains(p)).Select(p=>Path.GetFileName(p)+": Unsupported file").ToList();
        if(valid.Length==0){Error(arabic?"الصيغة غير مدعومة.":"Unsupported file format.");return;}
        ConfirmResult? choice;
        using(var dlg=new ConfirmDialog(ui,valid,outputOverride,AppSettings.Invisible,imageFit)){if(dlg.ShowDialog(this)!=DialogResult.OK||dlg.Result==null)return;choice=dlg.Result;}
        imageFit=choice.Fit;SyncFit();SaveFit();
        await Work(async()=>
        {
            var result=await Task.Run(()=>
            {
                var errors=new List<string>(errors0);var created=new List<string>();var undoItems=new List<UndoItem>();
                foreach(var path in valid)
                {
                    try{var bytes=ImageConverter.ToIcon(path,choice.Fit);string dest=FolderEngine.Destination(path,choice.Location);
                        var made=choice.Invisible?FolderEngine.CreateInvisible(dest,bytes):choice.Name!=null?FolderEngine.CreateNamed(dest,choice.Name,bytes):FolderEngine.Create(dest,path,bytes);created.Add(made);undoItems.Add(new UndoItem{Kind="created",Folder=made});}
                    catch(Exception e){errors.Add(Path.GetFileName(path)+": "+e.Message);}
                }
                UndoLog.Add($"New folders created ({undoItems.Count})",undoItems);
                return (created,errors);
            });
                        RefreshUndo();SetStatus($"Created {result.created.Count} folder(s).",$"تم إنشاء {result.created.Count} مجلد.");
            if(result.errors.Count>0)MsgBox.Show(this,string.Join("\r\n",result.errors.Take(12)),arabic?"ملفات لم تكتمل":"Files not completed",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        });
    }
    void AudioFlow(string file)
    {
        AudioInfo info;
        try{info=AudioTags.Read(file);}catch(Exception e){Error((arabic?"تعذر قراءة الأغنية. ":"Could not read this song. ")+e.Message);return;}
        using var dlg=new AudioDialog(ui,file,info);dlg.ShowDialog(this);
        if(dlg.Saved)SetStatus("Saved inside: "+Path.GetFileName(file),"اتحفظ جوه: "+Path.GetFileName(file));
    }
    void OpenExportFolder(){if(lastExportDir==null||!Directory.Exists(lastExportDir)){lastLabelFix();return;}try{Process.Start(new ProcessStartInfo("explorer.exe","\""+lastExportDir+"\""){UseShellExecute=true});}catch(Exception e){Error(e.Message);}}
    void lastLabelFix(){lastExportDir=null;Localize();}
    async Task ExportImageFolder()
    {
        if(busy)return;
        using var source=new FolderBrowserDialog{Description=arabic?"اختار فولدر الصور (بدون المجلدات الفرعية)":"Choose image folder (not recursive)",UseDescriptionForTitle=true};
        if(source.ShowDialog(this)!=DialogResult.OK)return;
        await Work(async()=>
        {
            var result=await Task.Run(()=>BatchExport.Run(source.SelectedPath,BatchExport.DefaultDestination(source.SelectedPath),imageFit));
            if(result.count>0&&Directory.Exists(result.folder))lastExportDir=result.folder;
            SetStatus($"Exported {result.count} ICO file(s).",$"تم حفظ {result.count} ملف ICO.");
            MsgBox.Show(this,(arabic?"مكان الحفظ: ":"Saved in: ")+result.folder+(result.errors.Count>0?"\r\n\r\n"+string.Join("\r\n",result.errors.Take(10)):""),"icona",MessageBoxButtons.OK,result.errors.Count>0?MessageBoxIcon.Warning:MessageBoxIcon.Information);
        });
    }
    async Task ApplyVideo(string target)
    {
        if(pendingIcon==null)return;string image=pendingIcon;string folder="";
        await Work(async()=>{folder=await Task.Run(()=>{var f=VideoFolder.Make(target,ImageConverter.ToIcon(image,imageFit),AppSettings.Invisible);UndoLog.Add("Video moved into a new folder: "+Path.GetFileName(target),new[]{new UndoItem{Kind="video",Folder=f,VideoFrom=Path.GetFullPath(target),VideoNow=Path.Combine(f,Path.GetFileName(target))}});return f;});RefreshUndo();pendingIcon=null;Localize();string shown=Path.GetFileName(folder).All(c=>c=='\u00A0')?"":Path.GetFileName(folder);SetStatus(shown.Length==0?"Video moved into its new folder (no name).":"Video moved into its new folder: "+shown,shown.Length==0?"تم نقل الفيديو لفولدر جديد (من غير اسم).":"تم نقل الفيديو لفولدر جديد: "+shown);});
    }
    async Task FolderFlow(string folder)
    {
        if(busy)return;SetMode(true);
        using var dlg=new IconSourceDialog(ui,Path.GetFileName(folder.TrimEnd('\\','/')),folder,false);
        if(dlg.ShowDialog(this)==DialogResult.OK&&dlg.Result!=null){pendingIcon=dlg.Result;await ApplyExisting(folder);}
        else Localize();
    }
    async Task VideoFlow(string videoFile)
    {
        if(busy)return;
        using var dlg=new IconSourceDialog(ui,Path.GetFileName(videoFile),Path.GetDirectoryName(Path.GetFullPath(videoFile)),true);
        if(dlg.ShowDialog(this)==DialogResult.OK&&dlg.Result!=null){pendingIcon=dlg.Result;await ApplyVideo(videoFile);}
    }
    async Task RestartExplorer()
    {
        if(busy)return;
        if(MsgBox.Show(this,arabic?"هنقفل مستكشف ويندوز ونفتحه تاني. الشريط السفلي وشاشات المجلدات المفتوحة هتقفل لحظات وتفتح من جديد. ملفاتك مش بتتأثر. نكمل؟":"Windows Explorer will close and start again. The taskbar and open folder windows disappear for a moment. Your files are not affected. Continue?","icona",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        await Work(async()=>{await ShellRefresh.Restart();SetStatus("Windows Explorer restarted.","تم إعادة تشغيل مستكشف ويندوز.");});
    }
    async Task ApplyExisting(string target)
    {
        if(pendingIcon==null)return;
        if(FolderEngine.HasIconFile(target)&&MsgBox.Show(this,arabic?"المجلد فيه ملف folder.ico بالفعل. استبداله؟ باقي ملفاتك مش هتتغير.":"This folder already contains folder.ico. Replace it? Other files will not change.","icona",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
        string source=pendingIcon;
        await Work(async()=>{await Task.Run(()=>{var bk=FolderEngine.TakeBackup(target);FolderEngine.Apply(target,ImageConverter.ToIcon(source,imageFit));UndoLog.Add("Icon applied: "+BatchFolders.Short(target),new[]{new UndoItem{Kind="restore",Folder=Path.GetFullPath(target),Backup=bk}});});RefreshUndo();pendingIcon=null;Localize();SetStatus("Folder icon applied.","تم تطبيق الأيقونة على المجلد.");});
    }
    async Task ResetFolders(string[] input)
    {
        if(busy)return;var folders=input.Where(Directory.Exists).ToArray();
        if(folders.Length==0){Error(arabic?"اسحب مجلدات بس.":"Drop folders only.");return;}
        string list=string.Join("\r\n",folders.Take(6).Select(f=>f))+(folders.Length>6?"\r\n+"+(folders.Length-6):"");
        if(MsgBox.Show(this,(folders.Length==1?(arabic?"إزالة تخصيص الأيقونة من المجلد ده؟\r\n":"Remove the custom icon from this folder?\r\n"):(arabic?$"إزالة تخصيص الأيقونة من {folders.Length} مجلد؟\r\n":$"Remove the custom icon from {folders.Length} folders?\r\n"))+list+"\r\n\r\n"+ResetTail(),arabic?"إزالة الأيقونة":"Reset icon",MessageBoxButtons.YesNo,AppSettings.PermanentDelete?MessageBoxIcon.Warning:MessageBoxIcon.Question,AppSettings.PermanentDelete)!=DialogResult.Yes)return;
        await Work(async()=>
        {
            int saved=0;var errors=await Task.Run(()=>{var er=new List<string>();var items=new List<UndoItem>();foreach(var f in folders){try{var bk=FolderEngine.TakeBackup(f);string? png=FolderEngine.Reset(f);if(png!=null)saved++;var after=FolderEngine.TakeBackup(f);if(bk.Ico?.Length!=after.Ico?.Length||!(bk.Ini??[]).SequenceEqual(after.Ini??[]))items.Add(new UndoItem{Kind="restore",Folder=bk.Folder,Backup=bk,Png=png});}catch(Exception e){er.Add(Path.GetFileName(f.TrimEnd('\\','/'))+": "+e.Message);}}UndoLog.Add(folders.Length==1?"Icon removed: "+BatchFolders.Short(folders[0]):$"Icon removed from {items.Count} folders",items);return er;});RefreshUndo();
            SetStatus($"Icon removed from {folders.Length-errors.Count} folder(s)."+(saved>0?" The picture is saved as folder-icon.png inside.":""),$"تمت إزالة الأيقونة من {folders.Length-errors.Count} مجلد."+(saved>0?" الصورة اتحفظت جوه كملف folder-icon.png.":""));
            if(errors.Count>0)MsgBox.Show(this,string.Join("\r\n",errors.Take(10)),arabic?"ملفات لم تكتمل":"Not completed",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        });
    }
    async Task Work(Func<Task> action)
    {
        busy=true;pulseOk=false;resizePanel.Enabled=false;feedbackTimer.Stop();foreach(var b in new Control[]{create,apply,videoBtn,audioBtn,coverBtn,batchBtn,renameBtn,browse,resetTile,exportTile,coverMedia,coverPic,batchTile,embedBtn,choose,defaultPath,close,batchExport,openIcons,refreshIcons,restartExplorer,gear,contact,undo})b.Enabled=false;
        progress.Visible=true;drop.Enabled=false;SetStatus("Working...","جاري التنفيذ...");
        try{await action();pulseOk=true;}catch(Exception e){Error((arabic?"تعذر إكمال العملية. ":"Could not complete the operation. ")+e.Message);SetStatus("Not completed. Check the selected files and permissions.","العملية لم تكتمل. راجع الملفات والصلاحيات.");}
        finally{busy=false;resizePanel.Enabled=true;RefreshUndo();foreach(var b in new Control[]{create,apply,videoBtn,audioBtn,coverBtn,batchBtn,renameBtn,browse,resetTile,exportTile,coverMedia,coverPic,batchTile,embedBtn,choose,defaultPath,close,batchExport,openIcons,refreshIcons,restartExplorer,gear,contact,undo})b.Enabled=true;drop.Enabled=true;progress.Visible=false;Localize();if(pulseOk)drop.Pulse();feedbackTimer.Start();}
    }
    void SetStatus(string en,string ar){statusEn=en;statusAr=ar;status.Text=arabic?ar:en;}
    void Error(string message)=>MsgBox.Show(this,message,"icona",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    protected override void Dispose(bool disposing){if(disposing){hoverTimer.Dispose();barTimer.Dispose();revealTimer.Dispose();fadeTimer.Dispose();feedbackTimer.Dispose();logo.Image?.Dispose();}base.Dispose(disposing);}
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int value,int size);
}


public sealed class DropCard : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Light{get;set;}
    bool hover; [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Hover{get=>hover;set{hover=value;Kick();}}
    float t,flash,phase,breath,okT;readonly System.Windows.Forms.Timer anim=new(){Interval=33};
    public void Pulse(){if(!Ui.Anim)return;flash=1;okT=.001f;anim.Start();}
    void Kick(){if(!Ui.Anim){t=hover?1:0;Invalidate();return;}anim.Start();}
    protected override void Dispose(bool disposing){if(disposing)anim.Dispose();base.Dispose(disposing);}
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Arabic{get;set;} [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public string Headline{get;set;}="";[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public string Description{get;set;}="";[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public string Caption{get;set;}="";
    public DropCard(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Hand;anim.Tick+=(_,_)=>{breath+=.08f;if(okT>0){okT+=.035f;if(okT>2.2f)okT=0;}float g=hover?1:0;t+=(g-t)*.3f;if(Math.Abs(g-t)<.03f)t=g;if(hover)phase+=.5f;if(flash>0){flash*=.86f;if(flash<.03f)flash=0;}Invalidate();if(!hover&&t==0&&flash==0&&okT==0)anim.Stop();};AccessibleRole=AccessibleRole.PushButton;AccessibleName="Drop icons or click to choose files";}
    protected override void OnPaint(PaintEventArgs e)
    {
        int S(int n)=>(int)Math.Round(n*DeviceDpi/96.0);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using var path=new GraphicsPath();int d=S(22);path.AddArc(1,1,d,d,180,90);path.AddArc(Width-d-2,1,d,d,270,90);path.AddArc(Width-d-2,Height-d-2,d,d,0,90);path.AddArc(1,Height-d-2,d,d,90,90);path.CloseFigure();
        var hotFill=Light?Color.FromArgb(248,233,198):Color.FromArgb(42,39,32);using var fill=new SolidBrush(Ui.Blend(Ui.Blend(BackColor,hotFill,t),ForeColor,.30*flash));g.FillPath(fill,path);
        for(int gw=10;gw>=2;gw-=4){using var glow=new Pen(Color.FromArgb((int)(34*Math.Max(t,flash)),ForeColor),gw);g.DrawPath(glow,path);}
        using var pen=new Pen(Ui.Blend(Color.FromArgb(67,73,86),ForeColor,Math.Max(t,Focused?1:0)),1.2f){DashStyle=DashStyle.Dash,DashOffset=phase};g.DrawPath(pen,path);
        using var plus=new Pen(ForeColor,2.3f){StartCap=LineCap.Round,EndCap=LineCap.Round};if(okT>0){float q=Math.Min(1,okT/1.0f),fade=okT>1.6f?Math.Max(0,(2.2f-okT)/.6f):1;using var ck=new Pen(Color.FromArgb((int)(255*fade),ForeColor),3.2f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};float cx=Width/2f,cy=S(25);var a=new PointF(cx-S(11),cy);var b=new PointF(cx-S(3),cy+S(8));var c=new PointF(cx+S(12),cy-S(9));float l1=0.4f;if(q<l1){g.DrawLine(ck,a,new PointF(a.X+(b.X-a.X)*q/l1,a.Y+(b.Y-a.Y)*q/l1));}else{float r=(q-l1)/(1-l1);g.DrawLine(ck,a,b);g.DrawLine(ck,b,new PointF(b.X+(c.X-b.X)*r,b.Y+(c.Y-b.Y)*r));}}
        else{float k=1+.18f*t+.25f*flash;int ar=(int)(S(9)*k);g.DrawLine(plus,Width/2-ar,S(25),Width/2+ar,S(25));g.DrawLine(plus,Width/2,S(25)-ar,Width/2,S(25)+ar);}
        var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
        if(Arabic)flags|=TextFormatFlags.RightToLeft;
        using var head=Ui.F(12,FontStyle.Bold);using var small=Ui.F(8.5f);
        TextRenderer.DrawText(g,Headline,head,new Rectangle(S(12),S(44),Width-S(24),S(29)),Light?Color.FromArgb(24,27,34):Color.White,flags);
        TextRenderer.DrawText(g,Description,small,new Rectangle(S(12),S(77),Width-S(24),S(22)),Light?Color.FromArgb(89,95,108):Color.FromArgb(170,179,194),flags);
        TextRenderer.DrawText(g,Caption,small,new Rectangle(S(12),S(107),Width-S(24),S(20)),ForeColor,flags);
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
}
