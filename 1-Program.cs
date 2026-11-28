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
        Application.ThreadException += (_,e)=>MessageBox.Show(e.Exception.Message,"icona",MessageBoxButtons.OK,MessageBoxIcon.Error);
        string? startFolder=null;if(args.Length==2&&args[0]=="--folder"&&Directory.Exists(args[1]))startFolder=args[1];
        else if(args.Length==1&&Directory.Exists(args[0]))startFolder=args[0];
        Application.Run(new MainForm(startFolder));
    }
}

public sealed class GlyphButton : Button
{
    public Action<Graphics,Rectangle,Color>? Glyph;
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Glyph?.Invoke(e.Graphics,ClientRectangle,ForeColor);}
}

public sealed class MainForm : Form
{
    readonly Ui ui=new();
    bool light{get=>ui.Light;set=>ui.Light=value;}
    bool arabic{get=>ui.Arabic;set=>ui.Arabic=value;}
    Color Bg=>ui.Bg; Color Card=>ui.Card; Color Muted=>ui.Muted; Color Gold=>ui.Gold; Color Ink=>ui.Ink;
    readonly System.Windows.Forms.Timer hoverTimer=new(){Interval=16};
    readonly Dictionary<Button,Color> baseColors=new(),hoverTargets=new();
    bool existing, video, audioMode, busy, loaded; string? outputOverride;
    string? pendingIcon;
    readonly GlyphButton close=new(), minimize=new();
    readonly Button create=new(), apply=new(), audioBtn=new(), browse=new(), reset=new(), choose=new(), videoBtn=new(), hideName=new(), batchExport=new(), refreshIcons=new(), defaultPath=new();
    readonly GlyphButton gear=new(), contact=new();
    readonly List<string> recentCreated=new();
    readonly Panel resizePanel=new();readonly Label resizeLabel=new();
    readonly RadioButton fitCenter=new(),fitCrop=new(),fitStretch=new(),fitAsIs=new();ImageFit imageFit=ImageFit.Stretch;
    readonly Label title=new(), subtitle=new(), pathLabel=new(), status=new();
    readonly PictureBox logo=new(); readonly DropCard drop=new();
    readonly ProgressBar progress=new(); readonly System.Windows.Forms.Timer feedbackTimer=new(){Interval=6500};
    string statusEn="Ready. Your original images stay unchanged.", statusAr="جاهز. ملفات الصور الأصلية مش هتتغير.";
    readonly string? startFolder;
    readonly LinkLabel store=new(), update=new(); readonly StoreMark storeMark=new(); UpdateInfo? updateInfo;
    public static string AppVersion=>(Assembly.GetExecutingAssembly().GetName().Version??new Version(1,0,0)).ToString(3);
    public MainForm(string? startFolder=null)
    {
        this.startFolder=startFolder;
        AppSettings.Load();
        if(AppSettings.Font!=null)Fonts.Apply(AppSettings.Font);
        arabic=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ar";
        if(AppSettings.Lang is "ar" or "en") arabic=AppSettings.Lang=="ar";
        light=AppSettings.Theme=="light";
        Text="icona"; ClientSize=new Size(480,636); AutoScaleMode=AutoScaleMode.Dpi;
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
        gear.Glyph=DrawGear;gear.AccessibleName="Settings";gear.Click+=async(_,_)=>await OpenSettings();
        contact.Text="\u2658";contact.Font=new Font("Segoe UI Symbol",13);contact.AccessibleName="Contact";contact.Click+=(_,_)=>{using var d=new ContactDialog(ui);d.ShowDialog(this);};
        foreach(Control c in new Control[]{this,title,subtitle,logo})c.MouseDown+=DragWindow;
        ButtonBase(create,"",new Rectangle(20,86,140,34),Card); ButtonBase(apply,"",new Rectangle(170,86,140,34),Card); ButtonBase(videoBtn,"",new Rectangle(320,86,140,34),Card);
        ButtonBase(audioBtn,"",new Rectangle(0,86,104,34),Card);
        create.Click+=(_,_)=>SetMode(false);apply.Click+=(_,_)=>SetMode(true);videoBtn.Click+=(_,_)=>SetMode(true,true);audioBtn.Click+=(_,_)=>SetAudio();
        drop.BackColor=Card;drop.ForeColor=Gold;Controls.Add(drop);
        drop.AllowDrop=true;drop.DragEnter+=DragIn;drop.DragLeave+=(_,_)=>{drop.Hover=false;};drop.DragDrop+=async(_,e)=>{drop.Hover=false;await HandlePaths(Paths(e));};
        drop.Click+=async(_,_)=>await Pick();drop.KeyDown+=async(_,e)=>{if(e.KeyCode is Keys.Enter or Keys.Space){e.Handled=true;await Pick();}};
        pathLabel.ForeColor=Muted;pathLabel.AutoEllipsis=true;Controls.Add(pathLabel);
        ButtonBase(choose,"",new Rectangle(354,349,106,28),Card);choose.Click+=(_,_)=>{using var dlg=new FolderBrowserDialog{InitialDirectory=outputOverride??"",Description=arabic?"مكان إنشاء المجلدات":"New folders location",UseDescriptionForTitle=true};if(dlg.ShowDialog(this)==DialogResult.OK){outputOverride=dlg.SelectedPath;Localize();}};
        ButtonBase(defaultPath,"",new Rectangle(262,349,86,28),Card);defaultPath.Click+=(_,_)=>{outputOverride=null;Localize();};
        ButtonBase(browse,"",new Rectangle(20,390,216,36),Gold);browse.ForeColor=Bg;browse.Click+=async(_,_)=>await Pick();
        ButtonBase(reset,"",new Rectangle(244,390,216,36),Card);reset.ForeColor=Color.FromArgb(241,163,153); reset.AllowDrop=true;
        reset.Click+=async(_,_)=>{using var dlg=new FolderBrowserDialog{Description=arabic?"اختار المجلد لإزالة الأيقونة":"Choose folder to reset",UseDescriptionForTitle=true};if(dlg.ShowDialog(this)==DialogResult.OK)await ResetFolder(dlg.SelectedPath);};
        reset.DragEnter+=(_,e)=>{if(!busy&&Paths(e) is var p&&p.Length==1&&Directory.Exists(p[0]))e.Effect=DragDropEffects.Link;};
        reset.DragDrop+=async(_,e)=>{var p=Paths(e);if(p.Length==1)await ResetFolder(p[0]);};
        ButtonBase(hideName,"",new Rectangle(20,435,440,32),Card);hideName.Click+=async(_,_)=>await HideNames();
        Controls.Add(resizePanel);
        resizeLabel.SetBounds(0,0,440,23);resizeLabel.ForeColor=Muted;resizePanel.Controls.Add(resizeLabel);
        var radios=new[]{fitCenter,fitCrop,fitStretch,fitAsIs};
        for(int i=0;i<radios.Length;i++){radios[i].SetBounds(i*110,27,110,25);radios[i].ForeColor=Color.White;radios[i].Cursor=Cursors.Hand;resizePanel.Controls.Add(radios[i]);}
        fitStretch.Checked=true;
        fitCenter.CheckedChanged+=(_,_)=>{if(fitCenter.Checked)imageFit=ImageFit.Center;};
        fitCrop.CheckedChanged+=(_,_)=>{if(fitCrop.Checked)imageFit=ImageFit.Crop;};
        fitStretch.CheckedChanged+=(_,_)=>{if(fitStretch.Checked)imageFit=ImageFit.Stretch;};
        fitAsIs.CheckedChanged+=(_,_)=>{if(fitAsIs.Checked)imageFit=ImageFit.AsIs;};
        ButtonBase(batchExport,"",new Rectangle(20,477,215,32),Card);batchExport.Click+=async(_,_)=>await ExportImageFolder();
        ButtonBase(refreshIcons,"",new Rectangle(245,477,215,32),Card);refreshIcons.Click+=async(_,_)=>await Work(async()=>{bool ran=await ShellRefresh.Run();SetStatus(ran?"Icon refresh requested. Explorer stays open.":"Shell notified. Windows cache utility is unavailable.",ran?"تم طلب تحديث الأيقونات بدون إغلاق المجلدات.":"تم تنبيه الواجهة. أداة كاش ويندوز غير متاحة.");});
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
    }
    static Color Blend(Color a,Color b,double p)=>Color.FromArgb((int)(a.R+(b.R-a.R)*p),(int)(a.G+(b.G-a.G)*p),(int)(a.B+(b.B-a.B)*p));
    void AnimateHover(Button b,Color target){if(!SystemInformation.IsMenuAnimationEnabled){b.BackColor=target;return;}hoverTargets[b]=target;hoverTimer.Start();}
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
        foreach(var r in new[]{fitCenter,fitCrop,fitStretch,fitAsIs})r.ForeColor=Ink;
        foreach(var b in new[]{choose,defaultPath,reset,hideName,batchExport,refreshIcons,gear,contact}){b.BackColor=Card;b.ForeColor=Ink;}
        contact.ForeColor=Gold;gear.ForeColor=Gold;
        reset.ForeColor=light?Color.FromArgb(165,50,40):Color.FromArgb(241,163,153);
        close.BackColor=minimize.BackColor=Bg;close.ForeColor=minimize.ForeColor=Ink;
        Color on=ui.On;
        bool nm=!existing&&!audioMode;
        create.BackColor=nm?on:Card;apply.BackColor=existing&&!video?on:Card;videoBtn.BackColor=video?on:Card;audioBtn.BackColor=audioMode?on:Card;
        create.ForeColor=nm?Gold:Muted;apply.ForeColor=existing&&!video?Gold:Muted;videoBtn.ForeColor=video?Gold:Muted;audioBtn.ForeColor=audioMode?Gold:Muted;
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
    protected override void OnShown(EventArgs e){base.OnShown(e);loaded=true;Localize();Ui.Round(this,L(16));try{int mode=2;DwmSetWindowAttribute(Handle,20,ref mode,4);}catch{} drop.Focus();RefreshMenuPath();UpdateCheck.CleanOld(Environment.ProcessPath??"");_=CheckUpdate();if(startFolder!=null)_=StartFromMenu();}
    void RefreshMenuPath(){try{string exe=Environment.ProcessPath??"";if(exe.Length>0&&ExplorerMenu.IsEnabled())ExplorerMenu.Enable(exe,MenuLabel());}catch{}}
    string MenuLabel()=>arabic?"تغيير أيقونة المجلد بـ icona":"Change folder icon with icona";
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
        if(MessageBox.Show(this,arabic?$"تحديث icona إلى {info.version.ToString(3)} دلوقتي؟ هنحمّل الملف من GitHub ونتأكد منه قبل الاستبدال، وبعدها البرنامج هيفتح تاني.":$"Update to {info.version.ToString(3)} now? The file is downloaded from GitHub and verified before it replaces this program, then the app restarts.",arabic?"تحديث":"Update",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        bool ok=false;
        await Work(async()=>
        {
            SetStatus("Downloading update...","جاري تحميل التحديث...");
            string file=await UpdateCheck.DownloadVerifiedAsync(info,exe);
            UpdateCheck.Swap(exe,file);ok=true;
        });
        if(ok){try{Process.Start(new ProcessStartInfo(exe){UseShellExecute=true});Close();}catch(Exception e){Error(e.Message);}}
    }
    async Task StartFromMenu()
    {
        await FolderFlow(startFolder!);
        Close();
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Ui.Round(this,L(16));}
    void DragWindow(object? s,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}}
    void SetMode(bool value,bool vid=false){if(busy)return;existing=value;video=vid;audioMode=false;pendingIcon=null;Localize();}
    void SetAudio(){if(busy)return;existing=false;video=false;audioMode=true;pendingIcon=null;Localize();}
    void SyncFit()
    {
        var r=imageFit switch{ImageFit.Center=>fitCenter,ImageFit.Crop=>fitCrop,ImageFit.AsIs=>fitAsIs,_=>fitStretch};r.Checked=true;
    }
    void Localize()
    {
        var rtl=ui.Rtl;
        foreach(var c in new Control[]{title,subtitle,create,apply,videoBtn,audioBtn,drop,browse,reset,status,hideName,batchExport,refreshIcons,store,choose,defaultPath})c.RightToLeft=rtl;
        title.Text="icona";subtitle.Text=arabic?"أيقونة صغيرة. ترتيب أحلى.":"Small icons. A tidier space.";
        title.TextAlign=subtitle.TextAlign=ContentAlignment.MiddleLeft;
        P(logo,20,14,48,48);P(title,76,14,215,28);P(subtitle,76,46,225,21);
        P(close,435,20,28,30);P(minimize,401,20,28,30);P(contact,355,20,38,30);P(gear,311,20,38,30);
        gear.AccessibleName=arabic?"الإعدادات":"Settings";contact.AccessibleName=arabic?"التواصل":"Contact";
        create.Text=arabic?"مجلد جديد":"New folder";apply.Text=arabic?"مجلد موجود":"Existing folder";videoBtn.Text=arabic?"فيديو في فولدر":"Video folder";audioBtn.Text=arabic?"أغنية":"Audio";
        P(create,20,86,104,34);P(apply,132,86,104,34);P(videoBtn,244,86,104,34);P(audioBtn,356,86,104,34);
        P(drop,20,133,440,139);
        drop.Arabic=arabic;
        drop.Headline=audioMode?(arabic?"اسحب الأغنية هنا":"Drop a song here"):existing&&pendingIcon!=null?(video?(arabic?"دلوقتي اسحب الفيديو هنا":"Now drop your video here"):(arabic?"دلوقتي اسحب المجلد هنا":"Now drop your folder here")):(arabic?"اسحب الأيقونات هنا":"Drop your icons here");
        drop.Description=audioMode?"MP3  •  M4A  •  FLAC  •  OGG  •  OPUS  •  WMA":existing&&pendingIcon!=null?Path.GetFileName(pendingIcon):(arabic?"أو اضغط لاختيار ملف  •  ICO / PNG / JPG / WEBP / EXE / DLL":"or click to browse  •  ICO / PNG / JPG / WEBP / EXE / DLL");
        drop.Caption=audioMode?(arabic?"الغلاف والبيانات والكلمات بتتحفظ جوه ملف الأغنية":"Cover, details and lyrics are saved inside the song file"):video?(arabic?"صورة واحدة، ثم فيديو واحد":"One image, then one video"):existing?(arabic?"أيقونة واحدة، ثم مجلد واحد":"One icon, then one existing folder"):(arabic?"كل أيقونة تتحول لمجلد جنبها":"One new folder per icon, next to it");drop.Invalidate();
        P(resizePanel,20,280,440,64);resizePanel.RightToLeft=rtl;resizePanel.Visible=!audioMode;
        resizeLabel.Text=arabic?"لو الصورة مش مربعة:":"If the source image is not squared:";resizeLabel.RightToLeft=rtl;resizeLabel.SetBounds(0,0,L(440),L(23));
        fitCenter.Text=arabic?"توسيط":"Center";fitCrop.Text=arabic?"قص":"Crop";fitStretch.Text=arabic?"تمديد":"Stretch";fitAsIs.Text=arabic?"زي ما هي":"As is";
        var fr=new[]{fitCenter,fitCrop,fitStretch,fitAsIs};
        for(int i=0;i<4;i++){fr[i].RightToLeft=rtl;fr[i].SetBounds(L(arabic?(3-i)*110:i*110),L(27),L(110),L(25));}
        // path row
        choose.Text=arabic?"تغيير المسار":"Change path";choose.Enabled=!existing&&!audioMode&&!busy;choose.Visible=!existing&&!audioMode;
        defaultPath.Text=arabic?"الافتراضي":"Default";defaultPath.Visible=!existing&&!audioMode&&outputOverride!=null;defaultPath.Enabled=!busy;
        pathLabel.Text=audioMode?(arabic?"بيتعدل ملف الأغنية نفسه (النسخة الاحتياطية اختيارية)":"Edits the song file itself (backup copy is optional)"):video?(arabic?"الفيديو هيتنقل (مش هيتنسخ) جوه فولدر جديد باسمه":"The video is moved, not copied, into a new folder named after it"):existing?(arabic?"ملفات المجلد الحالية تفضل زي ما هي":"Your existing files stay where they are"):(outputOverride??(arabic?"بيتحفظ جنب ملف الأيقونة (الافتراضي)":"Saved next to the icon file (default)"));
        P(choose,354,349,106,28);P(defaultPath,262,349,86,28);
        P(pathLabel,20,352,existing||audioMode?440:(outputOverride!=null?236:326),22);
        pathLabel.RightToLeft=existing||audioMode||outputOverride==null?rtl:RightToLeft.No;pathLabel.TextAlign=ContentAlignment.MiddleLeft;
        browse.Text=audioMode?(arabic?"اختيار أغنية":"Choose song"):existing&&pendingIcon!=null?(video?(arabic?"اختيار الفيديو":"Choose video"):(arabic?"اختيار المجلد":"Choose folder")):(arabic?"اختيار أيقونات":"Choose icons");
        reset.Text=arabic?"إزالة الأيقونة":"Reset folder icon";
        P(browse,20,390,audioMode?440:216,36);P(reset,244,390,216,36);reset.Visible=!audioMode;
        hideName.Text=arabic?"مسح اسم الفولدر الجديد":"Hide new folder name";hideName.Enabled=!existing&&!audioMode&&!busy;hideName.Visible=!existing&&!audioMode;P(hideName,20,435,440,32);
        batchExport.Text=arabic?"تحويل فولدر صور لأيقونات":"Folder to ICO";refreshIcons.Text=arabic?"تحديث الأيقونات":"Refresh icons";
        P(batchExport,20,477,215,32);P(refreshIcons,245,477,215,32);
        P(progress,20,523,440,3);P(status,20,531,440,21);
        P(storeMark,20,563,26,26);store.Text="icon store";P(store,54,565,150,23);
        if(update.Visible){update.Text=(arabic?"تحديث جديد متاح: ":"Update available: v")+update.Tag+(arabic?"  (اضغط للتحميل)":" (click to download)");update.RightToLeft=rtl;P(update,20,596,440,23);}
        status.Text=arabic?statusAr:statusEn;status.TextAlign=ContentAlignment.MiddleLeft;ApplyTheme();
    }
    static string[] Paths(DragEventArgs e)=>e.Data?.GetData(DataFormats.FileDrop) as string[] ?? [];
    void DragIn(object? sender,DragEventArgs e)
    {
        if(busy)return;var p=Paths(e);
        if(audioMode){bool ok=p.Length==1&&File.Exists(p[0])&&AudioTags.IsSupported(p[0]);e.Effect=ok?DragDropEffects.Copy:DragDropEffects.None;drop.Hover=ok;return;}
        bool okay=p.Length>0 && ((!existing&&(p.Any(ImageConverter.IsSupported)||(p.Length==1&&Directory.Exists(p[0])))) || (existing&&p.Length==1&&(ImageConverter.IsSupported(p[0])||(pendingIcon!=null&&(video?File.Exists(p[0])&&VideoFolder.IsSupported(p[0]):Directory.Exists(p[0])))||(!video&&pendingIcon==null&&Directory.Exists(p[0])))));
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
        if(existing&&pendingIcon!=null)
        {
            using var folder=new FolderBrowserDialog{Description=arabic?"اختار المجلد المطلوب":"Choose existing folder",UseDescriptionForTitle=true};
            if(folder.ShowDialog(this)==DialogResult.OK)await ApplyExisting(folder.SelectedPath);return;
        }
        using var dialog=new OpenFileDialog{Filter="Icons & images|*.ico;*.png;*.jpg;*.jpeg;*.webp;*.exe;*.dll",Multiselect=!existing,Title=video?(arabic?"اختيار صورة الغلاف":"Choose cover image"):(arabic?"اختيار الأيقونات":"Choose icons")};
        if(dialog.ShowDialog(this)==DialogResult.OK)await HandlePaths(dialog.FileNames);
    }
    async Task HandlePaths(string[] paths)
    {
        if(busy||paths.Length==0)return;
        if(audioMode){if(paths.Length!=1||!File.Exists(paths[0])||!AudioTags.IsSupported(paths[0])){Error(arabic?"اسحب أغنية واحدة بصيغة مدعومة.":"Drop one supported song file.");return;}AudioFlow(paths[0]);return;}
        if(!existing&&paths.Length==1&&Directory.Exists(paths[0])){await FolderFlow(paths[0]);return;}
        if(existing&&!video&&pendingIcon==null&&paths.Length==1&&Directory.Exists(paths[0])){await FolderFlow(paths[0]);return;}
        if(existing)
        {
            if(paths.Length!=1){Error(arabic?"اختار أيقونة واحدة ومجلد واحد في الوضع ده.":"Choose one icon and one folder in this mode.");return;}
            if(video&&File.Exists(paths[0])&&VideoFolder.IsSupported(paths[0])){if(pendingIcon==null){Error(arabic?"اسحب الصورة الأول.":"Drop an image first.");return;}await ApplyVideo(paths[0]);return;}
            if(!video&&Directory.Exists(paths[0])) {if(pendingIcon==null){Error(arabic?"اسحب الأيقونة الأول.":"Drop an icon first.");return;}await ApplyExisting(paths[0]);return;}
            if(!ImageConverter.IsSupported(paths[0])){Error(arabic?"الصيغة غير مدعومة.":"Unsupported file format.");return;}
            pendingIcon=paths[0];Localize();if(video)SetStatus("Image selected. Drop or choose the video.","الصورة جاهزة. اسحب الفيديو أو اختاره بالزر.");else SetStatus("Icon selected. Drop or choose the target folder.","الأيقونة جاهزة. اسحب المجلد أو اختاره بالزر.");return;
        }
        var valid=paths.Where(p=>File.Exists(p)&&ImageConverter.IsSupported(p)).ToArray();
        var errors0=paths.Where(p=>!valid.Contains(p)).Select(p=>Path.GetFileName(p)+": Unsupported file").ToList();
        if(valid.Length==0){Error(arabic?"الصيغة غير مدعومة.":"Unsupported file format.");return;}
        ConfirmResult? choice;
        using(var dlg=new ConfirmDialog(ui,valid,outputOverride,AppSettings.Invisible,imageFit)){if(dlg.ShowDialog(this)!=DialogResult.OK||dlg.Result==null)return;choice=dlg.Result;}
        imageFit=choice.Fit;SyncFit();
        await Work(async()=>
        {
            var result=await Task.Run(()=>
            {
                var errors=new List<string>(errors0);var created=new List<string>();
                foreach(var path in valid)
                {
                    try{var bytes=ImageConverter.ToIcon(path,choice.Fit);string dest=FolderEngine.Destination(path,choice.Location);
                        created.Add(choice.Invisible?FolderEngine.CreateInvisible(dest,bytes):choice.Name!=null?FolderEngine.CreateNamed(dest,choice.Name,bytes):FolderEngine.Create(dest,path,bytes));}
                    catch(Exception e){errors.Add(Path.GetFileName(path)+": "+e.Message);}
                }
                return (created,errors);
            });
            recentCreated.Clear();recentCreated.AddRange(result.created);
            SetStatus($"Created {result.created.Count} folder(s).",$"تم إنشاء {result.created.Count} مجلد.");
            if(result.errors.Count>0)MessageBox.Show(this,string.Join("\r\n",result.errors.Take(12)),arabic?"ملفات لم تكتمل":"Files not completed",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        });
    }
    void AudioFlow(string file)
    {
        AudioInfo info;
        try{info=AudioTags.Read(file);}catch(Exception e){Error((arabic?"تعذر قراءة الأغنية. ":"Could not read this song. ")+e.Message);return;}
        using var dlg=new AudioDialog(ui,file,info);dlg.ShowDialog(this);
        if(dlg.Saved)SetStatus("Saved inside: "+Path.GetFileName(file),"اتحفظ جوه: "+Path.GetFileName(file));
    }
    async Task ExportImageFolder()
    {
        if(busy)return;
        using var source=new FolderBrowserDialog{Description=arabic?"اختار فولدر الصور (بدون المجلدات الفرعية)":"Choose image folder (not recursive)",UseDescriptionForTitle=true};
        if(source.ShowDialog(this)!=DialogResult.OK)return;
        using var dest=new FolderBrowserDialog{Description=arabic?"اختار مكان الحفظ. هنعمل فولدر جديد بدون استبدال ملفاتك":"Choose output location. A new folder is created; nothing is overwritten.",UseDescriptionForTitle=true};
        if(dest.ShowDialog(this)!=DialogResult.OK)return;
        await Work(async()=>
        {
            var result=await Task.Run(()=>BatchExport.Run(source.SelectedPath,dest.SelectedPath,imageFit));
            SetStatus($"Exported {result.count} ICO file(s).",$"تم حفظ {result.count} ملف ICO.");
            MessageBox.Show(this,(arabic?"مكان الحفظ: ":"Saved in: ")+result.folder+(result.errors.Count>0?"\r\n\r\n"+string.Join("\r\n",result.errors.Take(10)):""),"icona",MessageBoxButtons.OK,result.errors.Count>0?MessageBoxIcon.Warning:MessageBoxIcon.Information);
        });
    }
    async Task HideNames()
    {
        if(busy||existing)return;
        if(recentCreated.Count==0){SetStatus("Create a new folder first, then use this button.","اعمل فولدر جديد الأول، وبعدها اضغط الزر ده.");return;}
        if(MessageBox.Show(this,arabic?"هنغيّر اسم الفولدر الجديد لمسافات غير مرئية، مش اسم فاضي حقيقي. لو أنشأت أكتر من فولدر، هيتغيروا كلهم. تقدر تسميهم تاني من ويندوز. نكمل؟":"Rename the folders just created to invisible spaces? Windows cannot use a truly empty name. All folders in the last batch will be renamed. You can rename them again in Windows.","icona",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        await Work(()=>
        {
            for(int i=0;i<recentCreated.Count;i++)recentCreated[i]=FolderEngine.HideNewFolderName(recentCreated[i]);
            recentCreated.Clear();SetStatus("Folder name hidden using invisible spaces.","تم إخفاء اسم الفولدر بمسافات غير مرئية.");return Task.CompletedTask;
        });
    }
    async Task ApplyVideo(string target)
    {
        if(pendingIcon==null)return;string image=pendingIcon;string folder="";
        await Work(async()=>{folder=await Task.Run(()=>VideoFolder.Make(target,ImageConverter.ToIcon(image,imageFit)));pendingIcon=null;Localize();SetStatus("Video moved into its new folder: "+Path.GetFileName(folder),"تم نقل الفيديو لفولدر جديد: "+Path.GetFileName(folder));});
    }
    async Task FolderFlow(string folder)
    {
        if(busy)return;SetMode(true);
        using var dialog=new OpenFileDialog{Filter="Icons & images|*.ico;*.png;*.jpg;*.jpeg;*.webp;*.exe;*.dll",Title=(arabic?"اختار أيقونة للمجلد: ":"Choose icon for: ")+Path.GetFileName(folder.TrimEnd('\\','/'))};
        if(dialog.ShowDialog(this)==DialogResult.OK&&ImageConverter.IsSupported(dialog.FileName)){pendingIcon=dialog.FileName;await ApplyExisting(folder);}
        else Localize();
    }
    async Task ApplyExisting(string target)
    {
        if(pendingIcon==null)return;
        if(FolderEngine.HasIconFile(target)&&MessageBox.Show(this,arabic?"المجلد فيه ملف folder.ico بالفعل. استبداله؟ باقي ملفاتك مش هتتغير.":"This folder already contains folder.ico. Replace it? Other files will not change.","icona",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
        string source=pendingIcon;
        await Work(async()=>{await Task.Run(()=>FolderEngine.Apply(target,ImageConverter.ToIcon(source,imageFit)));pendingIcon=null;Localize();SetStatus("Folder icon applied.","تم تطبيق الأيقونة على المجلد.");});
    }
    async Task ResetFolder(string folder)
    {
        if(busy)return;
        if(MessageBox.Show(this,(arabic?"إزالة تخصيص الأيقونة من المجلد ده؟\r\n":"Remove the custom icon from this folder?\r\n")+folder+"\r\n\r\n"+(arabic?"هنحذف ملف الأيقونة الداخلي المرتبط فقط، ونحافظ على ملفاتك وإعدادات المجلد الأخرى.":"Only the linked folder.ico is deleted. Your files and unrelated folder settings are kept."),arabic?"إزالة الأيقونة":"Reset icon",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        await Work(async()=>{await Task.Run(()=>FolderEngine.Reset(folder));SetStatus("Folder icon reset.","تمت إزالة الأيقونة.");});
    }
    async Task Work(Func<Task> action)
    {
        busy=true;resizePanel.Enabled=false;feedbackTimer.Stop();foreach(var b in new Button[]{create,apply,videoBtn,audioBtn,browse,reset,choose,defaultPath,close,batchExport,refreshIcons,gear,contact})b.Enabled=false;
        progress.Visible=true;drop.Enabled=false;SetStatus("Working...","جاري التنفيذ...");
        try{await action();}catch(Exception e){Error((arabic?"تعذر إكمال العملية. ":"Could not complete the operation. ")+e.Message);SetStatus("Not completed. Check the selected files and permissions.","العملية لم تكتمل. راجع الملفات والصلاحيات.");}
        finally{busy=false;resizePanel.Enabled=true;foreach(var b in new Button[]{create,apply,videoBtn,audioBtn,browse,reset,choose,defaultPath,close,batchExport,refreshIcons,gear,contact})b.Enabled=true;drop.Enabled=true;progress.Visible=false;Localize();feedbackTimer.Start();}
    }
    void SetStatus(string en,string ar){statusEn=en;statusAr=ar;status.Text=arabic?ar:en;}
    void Error(string message)=>MessageBox.Show(this,message,"icona",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    protected override void Dispose(bool disposing){if(disposing){hoverTimer.Dispose();feedbackTimer.Dispose();logo.Image?.Dispose();}base.Dispose(disposing);}
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int value,int size);
}


public sealed class DropCard : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Light{get;set;}
    bool hover; [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Hover{get=>hover;set{hover=value;Invalidate();}}
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Arabic{get;set;} [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public string Headline{get;set;}="";[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public string Description{get;set;}="";[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public string Caption{get;set;}="";
    public DropCard(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.PushButton;AccessibleName="Drop icons or click to choose files";}
    protected override void OnPaint(PaintEventArgs e)
    {
        int S(int n)=>(int)Math.Round(n*DeviceDpi/96.0);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using var path=new GraphicsPath();int d=S(22);path.AddArc(1,1,d,d,180,90);path.AddArc(Width-d-2,1,d,d,270,90);path.AddArc(Width-d-2,Height-d-2,d,d,0,90);path.AddArc(1,Height-d-2,d,d,90,90);path.CloseFigure();
        using var fill=new SolidBrush(Hover?(Light?Color.FromArgb(248,233,198):Color.FromArgb(42,39,32)):BackColor);g.FillPath(fill,path);
        using var pen=new Pen(Hover||Focused?ForeColor:Color.FromArgb(67,73,86),1.2f){DashStyle=DashStyle.Dash};g.DrawPath(pen,path);
        using var plus=new Pen(ForeColor,2.3f){StartCap=LineCap.Round,EndCap=LineCap.Round};g.DrawLine(plus,Width/2-S(9),S(25),Width/2+S(9),S(25));g.DrawLine(plus,Width/2,S(16),Width/2,S(34));
        var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
        if(Arabic)flags|=TextFormatFlags.RightToLeft;
        using var head=Ui.F(12,FontStyle.Bold);using var small=Ui.F(8.5f);
        TextRenderer.DrawText(g,Headline,head,new Rectangle(S(12),S(44),Width-S(24),S(29)),Light?Color.FromArgb(24,27,34):Color.White,flags);
        TextRenderer.DrawText(g,Description,small,new Rectangle(S(12),S(77),Width-S(24),S(22)),Light?Color.FromArgb(89,95,108):Color.FromArgb(170,179,194),flags);
        TextRenderer.DrawText(g,Caption,small,new Rectangle(S(12),S(107),Width-S(24),S(20)),ForeColor,flags);
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
}
