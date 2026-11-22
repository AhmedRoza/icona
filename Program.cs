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
        Application.ThreadException += (_,e)=>MessageBox.Show(e.Exception.Message,"icon",MessageBoxButtons.OK,MessageBoxIcon.Error);
        if(args.Length==2 && args[0]=="--self-test") { SelfTests.Run(args[1]); return; }
        string? startFolder=null;if(args.Length==2&&args[0]=="--folder"&&Directory.Exists(args[1]))startFolder=args[1];
        else if(args.Length==1&&Directory.Exists(args[0]))startFolder=args[0];
        Application.Run(new MainForm(startFolder));
    }
}

public sealed class MainForm : Form
{
    bool light;
    Color Bg=>light?Color.White:Color.Black;
    Color Card=>light?Color.FromArgb(243,244,247):Color.FromArgb(18,20,25);
    Color Muted=>light?Color.FromArgb(89,95,108):Color.FromArgb(157,167,186);
    Color Gold=>light?Color.FromArgb(130,86,12):Color.FromArgb(235,192,102);
    Color Ink=>light?Color.FromArgb(24,27,34):Color.White;
    readonly System.Windows.Forms.Timer hoverTimer=new(){Interval=16};
    readonly Dictionary<Button,Color> baseColors=new(),hoverTargets=new();
    bool arabic, existing, video, busy, loaded; string output=Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
    string? pendingIcon; readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FolderIcon","language.txt");
    readonly Button lang=new(), close=new(), minimize=new(), create=new(), apply=new(), browse=new(), reset=new(), choose=new(), videoBtn=new(), hideName=new(), batchExport=new(),checkNow=new(),theme=new(),refreshIcons=new();
    readonly List<string> recentCreated=new();
    readonly Panel resizePanel=new();readonly Label resizeLabel=new();
    readonly RadioButton fitCenter=new(),fitCrop=new(),fitStretch=new();ImageFit imageFit=ImageFit.Stretch;
    readonly Label title=new(), subtitle=new(), pathLabel=new(), status=new(), footer=new();
    readonly LinkLabel whatsapp=new(), instagram=new(); readonly PictureBox logo=new(); readonly DropCard drop=new();
    readonly ProgressBar progress=new(); readonly Panel line=new(); readonly System.Windows.Forms.Timer feedbackTimer=new(){Interval=6500};
    string statusEn="Ready. Your original images stay unchanged.", statusAr="جاهز. ملفات الصور الأصلية مش هتتغير.";
    readonly string? startFolder;
    readonly CheckBox menuBox=new(); readonly LinkLabel store=new(), update=new(); UpdateInfo? updateInfo;
    public MainForm(string? startFolder=null)
    {
        this.startFolder=startFolder;
        arabic=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ar";
        try {string s=File.ReadAllText(settings).Trim(); if(s is "ar" or "en") arabic=s=="ar";}catch{}
        try{light=File.ReadAllText(settings+".theme").Trim()=="light";}catch{}
        Text="icon"; ClientSize=new Size(480,670); AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.CenterScreen; BackColor=Bg; ForeColor=Color.White;
        Font=new Font("Segoe UI",9); DoubleBuffered=true;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FolderIcon.AppIcon.ico")) if(stream!=null) Icon=new Icon(stream);
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FolderIcon.AppLogo.png")) if(stream!=null) logo.Image=new Bitmap(stream);
        logo.SizeMode=PictureBoxSizeMode.Zoom; logo.SetBounds(20,18,44,44); Controls.Add(logo);
        title.Font=new Font("Segoe UI",15,FontStyle.Bold); title.SetBounds(76,17,200,28); Controls.Add(title);
        subtitle.ForeColor=Muted; subtitle.SetBounds(76,47,250,21); Controls.Add(subtitle);
        ButtonBase(lang,"AR",new Rectangle(340,23,48,28),Card); lang.Click+=(_,_)=>{arabic=!arabic;try{Directory.CreateDirectory(Path.GetDirectoryName(settings)!);File.WriteAllText(settings,arabic?"ar":"en");}catch{} Localize();};
        ButtonBase(theme,"",new Rectangle(287,23,42,28),Card);theme.Click+=(_,_)=>{light=!light;try{Directory.CreateDirectory(Path.GetDirectoryName(settings)!);File.WriteAllText(settings+".theme",light?"light":"dark");}catch{}Localize();};
        hoverTimer.Tick+=(_,_)=>TickHover();
        ButtonBase(minimize,"-",new Rectangle(397,20,29,30),Bg); minimize.AccessibleName="Minimize"; minimize.Click+=(_,_)=>WindowState=FormWindowState.Minimized;
        ButtonBase(close,"×",new Rectangle(435,20,28,30),Bg); close.Font=new Font("Segoe UI",16); close.AccessibleName="Close"; close.Click+=(_,_)=>{if(!busy)Close();};
        foreach(Control c in new Control[]{this,title,subtitle,logo})c.MouseDown+=DragWindow;
        ButtonBase(create,"",new Rectangle(20,86,140,34),Card); ButtonBase(apply,"",new Rectangle(170,86,140,34),Card); ButtonBase(videoBtn,"",new Rectangle(320,86,140,34),Card);
        create.Click+=(_,_)=>SetMode(false);apply.Click+=(_,_)=>SetMode(true);videoBtn.Click+=(_,_)=>SetMode(true,true);
        drop.SetBounds(20,133,440,139);drop.BackColor=Card;drop.ForeColor=Gold;Controls.Add(drop);
        drop.AllowDrop=true;drop.DragEnter+=DragIn;drop.DragLeave+=(_,_)=>{drop.Hover=false;};drop.DragDrop+=async(_,e)=>{drop.Hover=false;await HandlePaths(Paths(e));};
        drop.Click+=async(_,_)=>await Pick();drop.KeyDown+=async(_,e)=>{if(e.KeyCode is Keys.Enter or Keys.Space){e.Handled=true;await Pick();}};
        pathLabel.ForeColor=Muted;pathLabel.AutoEllipsis=true;pathLabel.SetBounds(20,352,326,22);Controls.Add(pathLabel);
        ButtonBase(choose,"",new Rectangle(354,349,106,28),Card);choose.Click+=(_,_)=>{using var dlg=new FolderBrowserDialog{InitialDirectory=output,Description=arabic?"مكان إنشاء المجلدات":"New folders location",UseDescriptionForTitle=true};if(dlg.ShowDialog(this)==DialogResult.OK){output=dlg.SelectedPath;Localize();}};
        ButtonBase(browse,"",new Rectangle(20,390,216,36),Gold);browse.ForeColor=Bg;browse.Click+=async(_,_)=>await Pick();
        ButtonBase(reset,"",new Rectangle(244,390,216,36),Card);reset.ForeColor=Color.FromArgb(241,163,153); reset.AllowDrop=true;
        reset.Click+=async(_,_)=>{using var dlg=new FolderBrowserDialog{Description=arabic?"اختار المجلد لإزالة الأيقونة":"Choose folder to reset",UseDescriptionForTitle=true};if(dlg.ShowDialog(this)==DialogResult.OK)await ResetFolder(dlg.SelectedPath);};
        reset.DragEnter+=(_,e)=>{if(!busy&&Paths(e) is var p&&p.Length==1&&Directory.Exists(p[0]))e.Effect=DragDropEffects.Link;};
        reset.DragDrop+=async(_,e)=>{var p=Paths(e);if(p.Length==1)await ResetFolder(p[0]);};
        ButtonBase(hideName,"",new Rectangle(20,435,440,32),Card);hideName.Click+=async(_,_)=>await HideNames();
        resizePanel.SetBounds(20,280,440,64);Controls.Add(resizePanel);
        resizeLabel.SetBounds(0,0,440,23);resizeLabel.ForeColor=Muted;resizePanel.Controls.Add(resizeLabel);
        var radios=new[]{fitCenter,fitCrop,fitStretch};
        for(int i=0;i<radios.Length;i++){radios[i].SetBounds(i*147,27,140,25);radios[i].ForeColor=Color.White;radios[i].Cursor=Cursors.Hand;resizePanel.Controls.Add(radios[i]);}
        fitStretch.Checked=true;
        fitCenter.CheckedChanged+=(_,_)=>{if(fitCenter.Checked)imageFit=ImageFit.Center;};
        fitCrop.CheckedChanged+=(_,_)=>{if(fitCrop.Checked)imageFit=ImageFit.Crop;};
        fitStretch.CheckedChanged+=(_,_)=>{if(fitStretch.Checked)imageFit=ImageFit.Stretch;};
        ButtonBase(batchExport,"",new Rectangle(20,477,140,32),Card);batchExport.Click+=async(_,_)=>await ExportImageFolder();
        ButtonBase(checkNow,"",new Rectangle(170,477,140,32),Card);checkNow.Click+=async(_,_)=>await CheckUpdate(true);
        ButtonBase(refreshIcons,"",new Rectangle(320,477,140,32),Card);refreshIcons.Click+=async(_,_)=>await Work(async()=>{bool ran=await ShellRefresh.Run();SetStatus(ran?"Icon refresh requested. Explorer stays open.":"Shell notified. Windows cache utility is unavailable.",ran?"تم طلب تحديث الأيقونات بدون إغلاق المجلدات.":"تم تنبيه الواجهة. أداة كاش ويندوز غير متاحة.");});
        progress.SetBounds(20,523,440,3);progress.Style=ProgressBarStyle.Marquee;progress.Visible=false;Controls.Add(progress);
        status.ForeColor=Muted;status.AutoEllipsis=true;status.SetBounds(20,531,440,21);Controls.Add(status);
        line.BackColor=Color.FromArgb(40,46,58);line.SetBounds(20,623,440,1);Controls.Add(line);
        footer.ForeColor=Muted;footer.Font=new Font("Segoe UI",8);footer.SetBounds(20,637,190,18);Controls.Add(footer);
        Link(whatsapp,"WhatsApp",new Rectangle(274,635,83,23),"https://wa.me/201095064150");
        Link(instagram,"Instagram",new Rectangle(370,635,90,23),"https://www.instagram.com/ahmed_roza_");
        menuBox.AutoSize=false;menuBox.SetBounds(20,562,300,24);menuBox.ForeColor=Color.White;menuBox.Cursor=Cursors.Hand;menuBox.FlatStyle=FlatStyle.Flat;
        try{menuBox.Checked=ExplorerMenu.IsEnabled();}catch{}
        menuBox.CheckedChanged+=(_,_)=>ToggleMenu();Controls.Add(menuBox);
        Link(store,"متجر ايقونات",new Rectangle(340,562,120,23),"https://www.iconarchive.com/");
        update.Visible=false;update.AutoEllipsis=true;update.SetBounds(20,592,440,23);update.LinkColor=Gold;update.ActiveLinkColor=Color.White;update.VisitedLinkColor=Gold;update.Cursor=Cursors.Hand;
        update.LinkClicked+=async(_,_)=>await DoUpdate();Controls.Add(update);
        feedbackTimer.Tick+=(_,_)=>{feedbackTimer.Stop();SetStatus("Ready. Your original images stay unchanged.","جاهز. ملفات الصور الأصلية مش هتتغير.");};
        FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
        Localize();
    }
    void ButtonBase(Button b,string text,Rectangle bounds,Color color)
    {
        b.Text=text;b.Bounds=bounds;b.BackColor=color;b.ForeColor=Color.White;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.Cursor=Cursors.Hand;b.Font=new Font("Segoe UI",9,FontStyle.Bold);b.UseVisualStyleBackColor=false;Controls.Add(b);
        b.Resize+=(_,_)=>Round(b,9);Round(b,9);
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
        foreach(var label in new[]{subtitle,pathLabel,status,footer,resizeLabel})label.ForeColor=Muted;
        title.ForeColor=Ink;menuBox.ForeColor=Ink;
        foreach(var r in new[]{fitCenter,fitCrop,fitStretch})r.ForeColor=Ink;
        foreach(var b in new[]{lang,theme,choose,reset,hideName,batchExport,checkNow,refreshIcons}){b.BackColor=Card;b.ForeColor=Ink;}
        reset.ForeColor=light?Color.FromArgb(165,50,40):Color.FromArgb(241,163,153);
        close.BackColor=minimize.BackColor=Bg;close.ForeColor=minimize.ForeColor=Ink;
        Color on=light?Color.FromArgb(248,233,198):Color.FromArgb(65,55,36);
        create.BackColor=!existing?on:Card;apply.BackColor=existing&&!video?on:Card;videoBtn.BackColor=video?on:Card;
        create.ForeColor=!existing?Gold:Muted;apply.ForeColor=existing&&!video?Gold:Muted;videoBtn.ForeColor=video?Gold:Muted;
        browse.BackColor=Gold;browse.ForeColor=light?Color.White:Color.Black;
        foreach(var l in new[]{whatsapp,instagram,store,update}){l.LinkColor=Gold;l.VisitedLinkColor=Gold;l.ActiveLinkColor=Ink;}
        line.BackColor=light?Color.FromArgb(219,222,229):Color.FromArgb(40,46,58);
        drop.BackColor=Card;drop.ForeColor=Gold;drop.Light=light;drop.Invalidate();
        foreach(var b in baseColors.Keys.ToArray())baseColors[b]=b.BackColor;
        theme.Text=arabic?(light?"أسود":"أبيض"):(light?"Dark":"Light");theme.AccessibleName=arabic?(light?"الوضع الأسود":"الوضع الأبيض"):(light?"AMOLED black theme":"White theme");
    }
    static void Round(Control control,int radius)
    {
        if(control.Width<1||control.Height<1)return;
        using var gp=new GraphicsPath();int d=radius*2;gp.AddArc(0,0,d,d,180,90);gp.AddArc(control.Width-d-1,0,d,d,270,90);gp.AddArc(control.Width-d-1,control.Height-d-1,d,d,0,90);gp.AddArc(0,control.Height-d-1,d,d,90,90);gp.CloseFigure();var old=control.Region;control.Region=new Region(gp);old?.Dispose();
    }
    void Link(LinkLabel l,string text,Rectangle bounds,string url)
    {
        l.Text=text;l.Bounds=bounds;l.LinkColor=Gold;l.ActiveLinkColor=Color.White;l.VisitedLinkColor=Gold;l.LinkBehavior=LinkBehavior.HoverUnderline;l.Cursor=Cursors.Hand;
        l.LinkClicked+=(_,_)=>{try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception e){Error(e.Message);}};Controls.Add(l);
    }
    int L(int value)=>(int)Math.Round(value*(loaded?DeviceDpi/96.0:1.0));
    protected override void OnDpiChanged(DpiChangedEventArgs e){base.OnDpiChanged(e);if(loaded)Localize();}
    protected override void OnShown(EventArgs e){base.OnShown(e);loaded=true;Localize();Round(this,L(16));try{int mode=2;DwmSetWindowAttribute(Handle,20,ref mode,4);}catch{} drop.Focus();RefreshMenuPath();UpdateCheck.CleanOld(Environment.ProcessPath??"");_=CheckUpdate();if(startFolder!=null)_=StartFromMenu();}
    void RefreshMenuPath(){try{string exe=Environment.ProcessPath??"";if(exe.Length>0&&ExplorerMenu.IsEnabled())ExplorerMenu.Enable(exe,MenuLabel());}catch{}}
    string MenuLabel()=>arabic?"تغيير أيقونة المجلد بـ icon":"Change folder icon with icon";
    bool togglingMenu;
    void ToggleMenu()
    {
        if(togglingMenu)return;
        try{if(menuBox.Checked)ExplorerMenu.Enable(Environment.ProcessPath??"",MenuLabel());else ExplorerMenu.Disable();
            SetStatus(menuBox.Checked?"Right-click menu added for this user.":"Right-click menu removed.",menuBox.Checked?"تمت إضافة القائمة بالكليك يمين.":"تمت إزالة القائمة.");}
        catch(Exception e){togglingMenu=true;menuBox.Checked=!menuBox.Checked;togglingMenu=false;Error(e.Message);}
    }
    async Task CheckUpdate(bool manual=false)
    {
        if(manual&&busy)return;if(manual){feedbackTimer.Stop();SetStatus("Checking for updates...","جاري التحقق من التحديثات...");}checkNow.Enabled=false;
        try
        {
            var current=Assembly.GetExecutingAssembly().GetName().Version??new Version(1,0,0);
            var result=manual?await UpdateCheck.QueryAsync(current):await UpdateCheck.CheckAsync(current);if(IsDisposed)return;
            if(result==null){if(manual)SetStatus("You are using the latest version.","أنت بتستخدم أحدث إصدار.");return;}
            updateInfo=result;update.Tag=result.version.ToString(3);update.Visible=true;Localize();
            if(manual)SetStatus("Update available. Use the download link below.","فيه تحديث جديد. اضغط رابط التحميل اللي تحت.");
        }
        catch{if(manual&&!IsDisposed)SetStatus("Could not check. Check your internet and try again.","تعذر التحقق. راجع الإنترنت وحاول تاني.");}
        finally{if(!IsDisposed)checkNow.Enabled=!busy;}
    }
    async Task DoUpdate()
    {
        var info=updateInfo;if(busy||info==null)return;string exe=Environment.ProcessPath??"";
        if(!UpdateCheck.CanSelfUpdate(info)||exe.Length==0||!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
        {try{Process.Start(new ProcessStartInfo(info.url){UseShellExecute=true});}catch(Exception e){Error(e.Message);}return;}
        if(MessageBox.Show(this,arabic?$"تحديث icon إلى {info.version.ToString(3)} دلوقتي؟ هنحمّل الملف من GitHub ونتأكد منه قبل الاستبدال، وبعدها البرنامج هيفتح تاني.":$"Update to {info.version.ToString(3)} now? The file is downloaded from GitHub and verified before it replaces this program, then the app restarts.",arabic?"تحديث":"Update",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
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
    protected override void OnResize(EventArgs e){base.OnResize(e);Round(this,16);}
    void DragWindow(object? s,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}}
    void SetMode(bool value,bool vid=false){if(busy)return;existing=value;video=vid;pendingIcon=null;Localize();}
    void Localize()
    {
        var rtl=arabic?RightToLeft.Yes:RightToLeft.No;
        foreach(var c in new Control[]{title,subtitle,create,apply,videoBtn,drop,browse,reset,footer,status})c.RightToLeft=rtl;
        title.Text="icon";subtitle.Text=arabic?"أيقونة صغيرة. ترتيب أحلى.":"Small icons. A tidier space.";
        title.TextAlign=subtitle.TextAlign=ContentAlignment.MiddleLeft;
        logo.Left=L(arabic?416:20);lang.Left=L(arabic?98:340);minimize.Left=L(arabic?57:397);close.Left=L(arabic?20:435);
        title.Left=L(arabic?215:76);title.Width=L(arabic?188:200);subtitle.Left=L(76);subtitle.Width=L(arabic?327:250);
        theme.Left=L(arabic?151:280);theme.Width=L(52);
        lang.Text=arabic?"EN":"AR";lang.AccessibleName=arabic?"Switch to English":"التبديل للعربية";
        create.Text=arabic?"مجلد جديد":"New folder";apply.Text=arabic?"مجلد موجود":"Existing folder";videoBtn.Text=arabic?"فيديو في فولدر":"Video folder";
        create.SetBounds(L(arabic?320:20),L(86),L(140),L(34));apply.SetBounds(L(170),L(86),L(140),L(34));videoBtn.SetBounds(L(arabic?20:320),L(86),L(140),L(34));
        bool m1=existing&&!video;Color on=Color.FromArgb(65,55,36);
        create.BackColor=!existing?on:Card;create.ForeColor=!existing?Gold:Muted;
        apply.BackColor=m1?on:Card;apply.ForeColor=m1?Gold:Muted;
        videoBtn.BackColor=video?on:Card;videoBtn.ForeColor=video?Gold:Muted;
        drop.Arabic=arabic;
        drop.Headline=existing&&pendingIcon!=null?(video?(arabic?"دلوقتي اسحب الفيديو هنا":"Now drop your video here"):(arabic?"دلوقتي اسحب المجلد هنا":"Now drop your folder here")):(arabic?"اسحب الأيقونات هنا":"Drop your icons here");
        drop.Description=existing&&pendingIcon!=null?Path.GetFileName(pendingIcon):(arabic?"أو اضغط لاختيار ملف  •  ICO / PNG / JPG / WEBP / EXE / DLL":"or click to browse  •  ICO / PNG / JPG / WEBP / EXE / DLL");
        drop.Caption=video?(arabic?"صورة واحدة، ثم فيديو واحد":"One image, then one video"):existing?(arabic?"أيقونة واحدة، ثم مجلد واحد":"One icon, then one existing folder"):(arabic?"كل أيقونة تتحول لمجلد باسمها":"One folder per icon, named after the file");drop.Invalidate();
        choose.Text=arabic?"تغيير المسار":"Change path";choose.Enabled=!existing&&!busy;
        pathLabel.Text=video?(arabic?"الفيديو هيتنقل (مش هيتنسخ) جوه فولدر جديد باسمه":"The video is moved, not copied, into a new folder named after it"):existing?(arabic?"ملفات المجلد الحالية تفضل زي ما هي":"Your existing files stay where they are"):output;
        choose.Left=L(arabic?20:354);pathLabel.Left=L(arabic?134:20);
        pathLabel.RightToLeft=existing?rtl:RightToLeft.No;pathLabel.TextAlign=ContentAlignment.MiddleLeft;
        browse.Text=existing&&pendingIcon!=null?(video?(arabic?"اختيار الفيديو":"Choose video"):(arabic?"اختيار المجلد":"Choose folder")):(arabic?"اختيار أيقونات":"Choose icons");
        batchExport.Text=arabic?"تحويل فولدر صور لأيقونات":"Folder to ICO";
        refreshIcons.Text=arabic?"تحديث الأيقونات":"Refresh icons";
        checkNow.Text=arabic?"التحقق من التحديثات":"Check updates";
        foreach(var button in new[]{batchExport,checkNow,refreshIcons})button.RightToLeft=rtl;
        batchExport.Left=L(arabic?320:20);checkNow.Left=L(170);refreshIcons.Left=L(arabic?20:320);
        resizeLabel.Text=arabic?"لو الصورة مش مربعة:":"If the source image is not squared:";
        resizeLabel.RightToLeft=rtl;
        fitCenter.Text=arabic?"توسيط":"Center";fitCrop.Text=arabic?"قص":"Crop";fitStretch.Text=arabic?"تمديد":"Stretch";
        foreach(var r in new[]{fitCenter,fitCrop,fitStretch})r.RightToLeft=rtl;
        fitCenter.Left=L(arabic?294:0);fitCrop.Left=L(147);fitStretch.Left=L(arabic?0:294);
        hideName.Text=arabic?"مسح اسم الفولدر الجديد":"Hide new folder name";
        hideName.RightToLeft=rtl;hideName.Enabled=!existing&&!busy;hideName.Visible=!existing;
        reset.Text=arabic?"إزالة الأيقونة":"Reset folder icon";
        browse.SetBounds(L(arabic?244:20),L(390),L(216),L(36));reset.SetBounds(L(arabic?20:244),L(390),L(216),L(36));
        footer.Text="Ahmed Roza";footer.TextAlign=ContentAlignment.MiddleLeft;
        footer.RightToLeft=RightToLeft.No;footer.TextAlign=arabic?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft;
        footer.Left=L(arabic?270:20);whatsapp.Left=L(arabic?20:274);instagram.Left=L(arabic?120:370);
        menuBox.Text=arabic?"إضافة \"تغيير الأيقونة\" لقائمة الكليك يمين":"Add to right-click menu";menuBox.RightToLeft=rtl;
        menuBox.Left=L(arabic?160:20);menuBox.Width=L(300);store.Left=L(arabic?20:340);store.Width=L(120);store.RightToLeft=rtl;
        if(update.Visible){update.Text=(arabic?"تحديث جديد متاح: ":"Update available: v")+update.Tag+(arabic?"  (اضغط للتحميل)":" (click to download)");update.RightToLeft=rtl;}
        status.Text=arabic?statusAr:statusEn;status.TextAlign=ContentAlignment.MiddleLeft;ApplyTheme();
    }
    static string[] Paths(DragEventArgs e)=>e.Data?.GetData(DataFormats.FileDrop) as string[] ?? [];
    void DragIn(object? sender,DragEventArgs e)
    {
        if(busy)return;var p=Paths(e);
        bool okay=p.Length>0 && ((!existing&&(p.Any(ImageConverter.IsSupported)||(p.Length==1&&Directory.Exists(p[0])))) || (existing&&p.Length==1&&(ImageConverter.IsSupported(p[0])||(pendingIcon!=null&&(video?File.Exists(p[0])&&VideoFolder.IsSupported(p[0]):Directory.Exists(p[0])))||(!video&&pendingIcon==null&&Directory.Exists(p[0])))));
        e.Effect=okay?DragDropEffects.Copy:DragDropEffects.None;drop.Hover=okay;
    }
    async Task Pick()
    {
        if(busy)return;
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
        await Work(async()=>
        {
            var result=await Task.Run(()=>
            {
                var errors=new List<string>();var created=new List<string>();
                foreach(var path in paths)
                {
                    try{if(!File.Exists(path)||!ImageConverter.IsSupported(path))throw new InvalidDataException("Unsupported file");var bytes=ImageConverter.ToIcon(path,imageFit);created.Add(FolderEngine.Create(output,path,bytes));}
                    catch(Exception e){errors.Add(Path.GetFileName(path)+": "+e.Message);}
                }
                return (created,errors);
            });
            recentCreated.Clear();recentCreated.AddRange(result.created);
            SetStatus($"Created {result.created.Count} folder(s).",$"تم إنشاء {result.created.Count} مجلد.");
            if(result.errors.Count>0)MessageBox.Show(this,string.Join("\r\n",result.errors.Take(12)),arabic?"ملفات لم تكتمل":"Files not completed",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        });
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
            MessageBox.Show(this,(arabic?"مكان الحفظ: ":"Saved in: ")+result.folder+(result.errors.Count>0?"\r\n\r\n"+string.Join("\r\n",result.errors.Take(10)):""),"icon",MessageBoxButtons.OK,result.errors.Count>0?MessageBoxIcon.Warning:MessageBoxIcon.Information);
        });
    }
    async Task HideNames()
    {
        if(busy||existing)return;
        if(recentCreated.Count==0){SetStatus("Create a new folder first, then use this button.","اعمل فولدر جديد الأول، وبعدها اضغط الزر ده.");return;}
        if(MessageBox.Show(this,arabic?"هنغيّر اسم الفولدر الجديد لمسافات غير مرئية، مش اسم فاضي حقيقي. لو أنشأت أكتر من فولدر، هيتغيروا كلهم. تقدر تسميهم تاني من ويندوز. نكمل؟":"Rename the folders just created to invisible spaces? Windows cannot use a truly empty name. All folders in the last batch will be renamed. You can rename them again in Windows.","icon",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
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
        if(FolderEngine.HasIconFile(target)&&MessageBox.Show(this,arabic?"المجلد فيه ملف folder.ico بالفعل. استبداله؟ باقي ملفاتك مش هتتغير.":"This folder already contains folder.ico. Replace it? Other files will not change.",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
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
        busy=true;resizePanel.Enabled=false;feedbackTimer.Stop();foreach(var b in new[]{lang,create,apply,videoBtn,browse,reset,choose,close,batchExport,checkNow,theme,refreshIcons})b.Enabled=false;
        progress.Visible=true;drop.Enabled=false;SetStatus("Working...","جاري التنفيذ...");
        try{await action();}catch(Exception e){Error((arabic?"تعذر إكمال العملية. ":"Could not complete the operation. ")+e.Message);SetStatus("Not completed. Check the selected files and permissions.","العملية لم تكتمل. راجع الملفات والصلاحيات.");}
        finally{busy=false;resizePanel.Enabled=true;foreach(var b in new[]{lang,create,apply,videoBtn,browse,reset,choose,close,batchExport,checkNow,theme,refreshIcons})b.Enabled=true;drop.Enabled=true;progress.Visible=false;Localize();feedbackTimer.Start();}
    }
    void SetStatus(string en,string ar){statusEn=en;statusAr=ar;status.Text=arabic?ar:en;}
    void Error(string message)=>MessageBox.Show(this,message,"icon",MessageBoxButtons.OK,MessageBoxIcon.Warning);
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
        using var head=new Font("Segoe UI",12,FontStyle.Bold);using var small=new Font("Segoe UI",8.5f);
        TextRenderer.DrawText(g,Headline,head,new Rectangle(S(12),S(44),Width-S(24),S(29)),Light?Color.FromArgb(24,27,34):Color.White,flags);
        TextRenderer.DrawText(g,Description,small,new Rectangle(S(12),S(77),Width-S(24),S(22)),Light?Color.FromArgb(89,95,108):Color.FromArgb(170,179,194),flags);
        TextRenderer.DrawText(g,Caption,small,new Rectangle(S(12),S(107),Width-S(24),S(20)),ForeColor,flags);
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
}
