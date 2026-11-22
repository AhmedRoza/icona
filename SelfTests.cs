using System.Text;
using System.Text.Json;

namespace FolderIcon;
internal static class SelfTests
{
    public static void Run(string root)
    {
        Directory.CreateDirectory(root);var results=new List<object>();
        void Test(string name,Action run){try{run();results.Add(new{name,passed=true,error=""});}catch(Exception e){results.Add(new{name,passed=false,error=e.ToString()});}}
        void Check(bool value,string message){if(!value)throw new Exception(message);}
        Test("branding_metadata_and_both_languages",()=>
        {
            var assembly=typeof(MainForm).Assembly;
            Check(assembly.GetName().Name=="icon","Wrong assembly name");
            Check(assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyProductAttribute),false).Cast<System.Reflection.AssemblyProductAttribute>().Single().Product=="icon","Wrong product name");
            Check(assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyTitleAttribute),false).Cast<System.Reflection.AssemblyTitleAttribute>().Single().Title=="icon","Wrong file title");
            Check(assembly.GetName().Version==new Version(1,0,3,0),"Wrong version");
            using var form=new MainForm();
            Check(((RadioButton)typeof(MainForm).GetField("fitStretch",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(form)!).Checked,"Stretch not default");
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            foreach(bool ar in new[]{false,true})
            {
                typeof(MainForm).GetField("arabic",flags)!.SetValue(form,ar);
                typeof(MainForm).GetMethod("Localize",flags)!.Invoke(form,null);
                Check(form.Text=="icon","Wrong window title");
                Check(((Label)typeof(MainForm).GetField("title",flags)!.GetValue(form)!).Text=="icon","Wrong visible title");
                Check(((Label)typeof(MainForm).GetField("footer",flags)!.GetValue(form)!).Text=="Ahmed Roza","Footer changed");
                string label=(string)typeof(MainForm).GetMethod("MenuLabel",flags)!.Invoke(form,null)!;
                Check(label.EndsWith("icon"),"Wrong menu branding");
            }
        });
        byte[]? baseIcon=null;string? created=null;
        foreach(string ext in new[]{"png","jpg","webp","ico"})Test("convert_"+ext,()=>
        {
            byte[] ico=ImageConverter.ToIcon(Path.Combine(root,"fixtures","sample."+ext));ImageConverter.ValidateIco(ico);
            File.WriteAllBytes(Path.Combine(root,"converted-"+ext+".ico"),ico);baseIcon??=ico;
            if(ext!="ico")Check(BitConverter.ToUInt16(ico,4)==7,"Expected seven ICO sizes including 256px");
        });
        Test("exe_and_dll_icon_extraction_without_execution",()=>
        {
            string self=Environment.ProcessPath!;byte[] ico=ImageConverter.ToIcon(self);ImageConverter.ValidateIco(ico);
            Check(BitConverter.ToUInt16(ico,4)==7,"EXE not seven sizes");
            string dll=Path.Combine(root,"test-icon.dll");File.Copy(self,dll);byte[] second=ImageConverter.ToIcon(dll);ImageConverter.ValidateIco(second);
            string bad=Path.Combine(root,"not-a-program.dll");File.WriteAllText(bad,"not a PE file");bool rejected=false;try{ImageConverter.ToIcon(bad);}catch(InvalidDataException){rejected=true;}Check(rejected,"Accepted iconless file");
            File.WriteAllBytes(Path.Combine(root,"extracted.ico"),ico);
        });
        Test("batch_export_keeps_sources_and_avoids_overwrites",()=>
        {
            string source=Path.Combine(root,"batch-source");Directory.CreateDirectory(source);
            foreach(string ext in new[]{"png","jpg","ico"})File.Copy(Path.Combine(root,"fixtures","sample."+ext),Path.Combine(source,"same."+ext));
            File.WriteAllText(Path.Combine(source,"bad.png"),"invalid");File.WriteAllText(Path.Combine(source,"keep.txt"),"keep");
            Directory.CreateDirectory(Path.Combine(source,"child"));File.Copy(Path.Combine(root,"fixtures","sample.png"),Path.Combine(source,"child","nested.png"));
            var result=BatchExport.Run(source,root,ImageFit.Center);Check(result.count==3&&result.errors.Count==1,"Wrong batch counts");
            Check(Directory.GetFiles(result.folder,"*.ico").Length==3,"Duplicate bases overwritten");
            foreach(string output in Directory.GetFiles(result.folder))ImageConverter.ValidateIco(File.ReadAllBytes(output));
            Check(Directory.GetFiles(source).Length==5&&File.ReadAllText(Path.Combine(source,"keep.txt"))=="keep","Sources changed");
            var second=BatchExport.Run(source,root,ImageFit.Stretch);Check(second.folder!=result.folder,"Export reused output folder");
        });
        Test("themes_match_language_and_keep_controls_readable",()=>
        {
            using var form=new MainForm();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            foreach(bool ar in new[]{false,true})foreach(bool light in new[]{false,true})
            {
                typeof(MainForm).GetField("arabic",flags)!.SetValue(form,ar);typeof(MainForm).GetField("light",flags)!.SetValue(form,light);typeof(MainForm).GetMethod("Localize",flags)!.Invoke(form,null);
                Check(form.BackColor==(light?Color.White:Color.Black),"Not white/AMOLED");
                foreach(string name in new[]{"batchExport","checkNow","refreshIcons","theme"}){var button=(Button)typeof(MainForm).GetField(name,flags)!.GetValue(form)!;Check(button.Text.Length>0,"Missing label");Check(button.BackColor!=button.ForeColor,"No contrast");}
            }
        });
        Test("non_square_center_crop_stretch_pixels",()=>
        {
            using var wide=new Bitmap(200,100);
            using(var g=Graphics.FromImage(wide)){g.Clear(Color.Red);g.FillRectangle(Brushes.Blue,50,0,100,100);}
            string path=Path.Combine(root,"wide.png");wide.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            foreach(var mode in Enum.GetValues<ImageFit>())
            {
                byte[] ico=ImageConverter.ToIcon(path,mode);ImageConverter.ValidateIco(ico);
                int off=(int)BitConverter.ToUInt32(ico,6+6*16+12),len=(int)BitConverter.ToUInt32(ico,6+6*16+8);
                using var stream=new MemoryStream(ico,off,len);using var frame=new Bitmap(stream);
                frame.Save(Path.Combine(root,"fit-"+mode+".png"),System.Drawing.Imaging.ImageFormat.Png);
                Check(frame.GetPixel(128,128).B>240,"Center pixel not blue");
                if(mode==ImageFit.Center){Check(frame.GetPixel(128,0).A==0,"Center not padded");Check(frame.GetPixel(5,128).R>240,"Center lost side");}
                if(mode==ImageFit.Crop){Check(frame.GetPixel(5,5).B>240&&frame.GetPixel(250,250).B>240,"Crop not centered square");}
                if(mode==ImageFit.Stretch){Check(frame.GetPixel(5,5).R>240&&frame.GetPixel(128,5).B>240,"Stretch not full square");}
            }
            Check(ImageConverter.ToIcon(path).SequenceEqual(ImageConverter.ToIcon(path,ImageFit.Stretch)),"Default not Stretch");
            using var tall=new Bitmap(100,200);using(var g=Graphics.FromImage(tall))g.Clear(Color.Green);
            using var center=ImageConverter.RenderSquare(tall,256,ImageFit.Center);Check(center.GetPixel(0,128).A==0,"Portrait Center not padded");
            foreach(var mode in new[]{ImageFit.Crop,ImageFit.Stretch}){using var sq=ImageConverter.RenderSquare(tall,256,mode);Check(sq.GetPixel(0,0).A==255&&sq.GetPixel(255,255).A==255,"Portrait mode not filled");}
        });
        Test("unicode_create_and_attributes",()=>
        {
            created=FolderEngine.Create(root,"أفلام عربية.png",baseIcon!);
            string ini=Path.Combine(created,"desktop.ini");byte[] bytes=File.ReadAllBytes(ini);
            Check(bytes[0]==255&&bytes[1]==254,"Missing UTF-16 LE BOM");Check(FolderEngine.DecodeIni(bytes)==FolderEngine.DefaultIni,"Exact desktop.ini mismatch");
            foreach(var name in new[]{"desktop.ini","folder.ico"})Check((File.GetAttributes(Path.Combine(created,name))&(FileAttributes.Hidden|FileAttributes.System))==(FileAttributes.Hidden|FileAttributes.System),"Missing hidden/system attributes");
            Check((File.GetAttributes(created)&(FileAttributes.ReadOnly|FileAttributes.System))!=0,"Missing folder customization attribute");
        });
        Test("duplicate_name_does_not_reuse",()=>{string second=FolderEngine.Create(root,"أفلام عربية.png",baseIcon!);Check(second!=created,"Reused folder");});
        Test("relative_icon_survives_move",()=>
        {
            string moved=Path.Combine(root,"تم نقل المجلد");Directory.Move(created!,moved);created=moved;
            string ini=FolderEngine.DecodeIni(File.ReadAllBytes(Path.Combine(moved,"desktop.ini")));
            Check(ini.Contains("IconResource=folder.ico,0"),"Not relative");Check(File.Exists(Path.Combine(moved,"folder.ico")),"Icon missing after move");
        });
        Test("move_into_different_parent_then_rename_parent",()=>
        {
            string outer=Path.Combine(root,"موقع آخر");Directory.CreateDirectory(outer);
            string moved=Path.Combine(outer,"مجلد الأيقونة");Directory.Move(created!,moved);
            string renamed=Path.Combine(root,"اسم الأب الجديد");Directory.Move(outer,renamed);created=Path.Combine(renamed,"مجلد الأيقونة");
            string text=FolderEngine.DecodeIni(File.ReadAllBytes(Path.Combine(created,"desktop.ini")));
            Check(text==FolderEngine.DefaultIni,"Relative resource changed after parent rename");
            Check(File.ReadAllBytes(Path.Combine(created,"folder.ico")).SequenceEqual(baseIcon!),"Icon bytes changed after moving");
        });
        Test("existing_folder_keeps_user_files_and_ini_settings",()=>
        {
            string target=Path.Combine(root,"مجلد موجود");Directory.CreateDirectory(target);File.WriteAllText(Path.Combine(target,"my-file.txt"),"Do not change");
            File.WriteAllText(Path.Combine(target,"desktop.ini"),"[.ShellClassInfo]\r\nInfoTip=وصف عربي\r\nIconFile=old.ico\r\nIconIndex=0\r\n[Other]\r\nKey=Value\r\n",Encoding.Unicode);
            FolderEngine.Apply(target,baseIcon!);string text=FolderEngine.DecodeIni(File.ReadAllBytes(Path.Combine(target,"desktop.ini")));
            Check(text.Contains("InfoTip=وصف عربي")&&text.Contains("Key=Value"),"Lost unrelated settings");Check(!text.Contains("IconFile="),"Old icon key remains");
            FolderEngine.Reset(target);text=FolderEngine.DecodeIni(File.ReadAllBytes(Path.Combine(target,"desktop.ini")));
            Check(!text.Contains("IconResource=")&&text.Contains("InfoTip=وصف عربي"),"Reset failed to preserve settings");Check(!File.Exists(Path.Combine(target,"folder.ico")),"Reset did not remove owned icon");Check(File.ReadAllText(Path.Combine(target,"my-file.txt"))=="Do not change","Changed user file");
        });
        Test("reset_generated_folder_is_clean",()=>{FolderEngine.Reset(created!);Check(!File.Exists(Path.Combine(created!,"desktop.ini")),"desktop.ini remains");Check(!File.Exists(Path.Combine(created!,"folder.ico")),"folder.ico remains");Check((File.GetAttributes(created!)&(FileAttributes.ReadOnly|FileAttributes.System))==0,"Customization attrs remain");});
        Test("unrelated_folder_ico_not_deleted",()=>{string dir=Path.Combine(root,"unrelated");Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"folder.ico"),"User file");FolderEngine.Reset(dir);Check(File.ReadAllText(Path.Combine(dir,"folder.ico"))=="User file","Deleted unrelated file");});
        Test("invalid_ico_rejected",()=>{bool rejected=false;try{ImageConverter.ValidateIco(new byte[24]);}catch(InvalidDataException){rejected=true;}Check(rejected,"Accepted invalid ICO");});
        Test("drive_root_rejected",()=>{bool rejected=false;try{FolderEngine.ValidateFolder(Path.GetPathRoot(root)!);}catch(IOException){rejected=true;}Check(rejected,"Accepted drive root");});
        Test("blank_names_unique_and_contents_preserved",()=>
        {
            string parent=Path.Combine(root,"blank-names");Directory.CreateDirectory(parent);
            string first=FolderEngine.Create(parent,"first.png",baseIcon!);File.WriteAllText(Path.Combine(first,"keep.txt"),"keep");
            string hidden=FolderEngine.HideNewFolderName(first);
            Check(Path.GetFileName(hidden)=="\u00A0","Not NBSP");Check(!Directory.Exists(first),"Old folder remains");
            Check(File.ReadAllText(Path.Combine(hidden,"keep.txt"))=="keep","Lost contents");
            Check(File.ReadAllBytes(Path.Combine(hidden,"folder.ico")).SequenceEqual(baseIcon!),"Lost icon");
            Check(FolderEngine.HideNewFolderName(hidden)==hidden,"Not idempotent");
            string second=FolderEngine.Create(parent,"second.png",baseIcon!);string hidden2=FolderEngine.HideNewFolderName(second);
            Check(Path.GetFileName(hidden2)=="\u00A0\u00A0","Collision not handled");
            Check(FolderEngine.DecodeIni(File.ReadAllBytes(Path.Combine(hidden2,"desktop.ini")))==FolderEngine.DefaultIni,"Lost relative icon");
        });
        Test("context_menu_opt_in_roundtrip",()=>
        {
            string k=@"Software\FolderIconTest\menu";
            try{Check(!ExplorerMenu.IsEnabled(null,k),"Enabled before opt-in");
                ExplorerMenu.Enable(@"C:\Tools\ايقونة.exe","x",null,k);Check(ExplorerMenu.IsEnabled(null,k),"Not enabled");
                Check(ExplorerMenu.RegisteredCommand(null,k)=="\"C:\\Tools\\ايقونة.exe\" --folder \"%1\"","Bad command: "+ExplorerMenu.RegisteredCommand(null,k));
                ExplorerMenu.Disable(null,k);Check(!ExplorerMenu.IsEnabled(null,k),"Not removed");}
            finally{Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\FolderIconTest",false);}
        });
        Test("default_state_has_no_menu_key_written_by_tests",()=>Check(!ExplorerMenu.IsEnabled(),"Real menu key present"));
        Test("update_check_parsing",()=>
        {
            var cur=new Version(1,0,2);
            Check(UpdateCheck.ParseNewer("{\"tag_name\":\"v1.0.3\",\"html_url\":\"https://github.com/AhmedRoza/Eqona/releases/tag/v1.0.3\"}",cur)?.version==new Version(1,0,3),"Newer missed");
            Check(UpdateCheck.ParseNewer("{\"tag_name\":\"v1.0.2\"}",cur)==null,"Same flagged");
            Check(UpdateCheck.ParseNewer("{\"tag_name\":\"v1.0.1\"}",cur)==null,"Older flagged");
            Check(UpdateCheck.ParseNewer("{\"tag_name\":\"junk\"}",cur)==null,"Junk flagged");
            Check(UpdateCheck.ParseNewer("{\"tag_name\":\"v2.0\",\"html_url\":\"https://evil.example/x\"}",cur)?.url=="https://github.com/AhmedRoza/Eqona/releases/latest","URL not restricted");
        });
        Test("video_moved_into_folder_not_copied",()=>
        {
            string dir=Path.Combine(root,"فيديوهات");Directory.CreateDirectory(dir);string vid=Path.Combine(dir,"رحلة 2026.mp4");byte[] data=[1,2,3,4,5,6,7,8];File.WriteAllBytes(vid,data);
            string folder=VideoFolder.Make(vid,baseIcon!);
            Check(Path.GetFileName(folder)=="رحلة 2026"&&Path.GetDirectoryName(folder)==dir,"Wrong folder name or place");
            Check(!File.Exists(vid),"Original still beside folder (copy, not move)");
            Check(File.ReadAllBytes(Path.Combine(folder,"رحلة 2026.mp4")).SequenceEqual(data),"Video missing or changed");
            Check(Directory.GetFiles(dir,"*",SearchOption.AllDirectories).Count(f=>f.EndsWith(".mp4"))==1,"More than one video file exists");
            Check(File.ReadAllBytes(Path.Combine(folder,"folder.ico")).SequenceEqual(baseIcon!),"Icon missing");
            Check(FolderEngine.DecodeIni(File.ReadAllBytes(Path.Combine(folder,"desktop.ini")))==FolderEngine.DefaultIni,"desktop.ini wrong");
            Check((File.GetAttributes(folder)&(FileAttributes.ReadOnly|FileAttributes.System))!=0,"Folder not customized");
            File.WriteAllBytes(vid,data);string second=VideoFolder.Make(vid,baseIcon!);Check(second!=folder&&Path.GetFileName(second)=="رحلة 2026 (2)","Existing folder reused or overwritten");
            Check(File.Exists(Path.Combine(folder,"رحلة 2026.mp4")),"First video disturbed");
        });
        Test("video_rejects_non_video",()=>{bool rejected=false;try{VideoFolder.Make(Path.Combine(root,"fixtures","sample.png"),baseIcon!);}catch(NotSupportedException){rejected=true;}Check(rejected,"Accepted png as video");Check(File.Exists(Path.Combine(root,"fixtures","sample.png")),"Moved a non-video");});
        Test("update_asset_parsing_and_verify_swap",()=>
        {
            string good=new string('a',64);
            string json="{\"tag_name\":\"v1.0.3\",\"assets\":[{\"browser_download_url\":\"https://github.com/AhmedRoza/Eqona/releases/download/v1.0.3/Eqona.exe\",\"size\":52000000,\"digest\":\"sha256:"+good+"\"}]}";
            var info=UpdateCheck.ParseNewer(json,new Version(1,0,2));Check(info!=null&&info.sha256==good&&UpdateCheck.CanSelfUpdate(info),"Asset not parsed");
            var bad=UpdateCheck.ParseNewer("{\"tag_name\":\"v1.0.3\",\"assets\":[{\"browser_download_url\":\"https://evil.example/Eqona.exe\",\"size\":52000000,\"digest\":\"sha256:"+good+"\"}]}",new Version(1,0,2));
            Check(bad!=null&&!UpdateCheck.CanSelfUpdate(bad),"Foreign asset allowed");
            Check(!UpdateCheck.CanSelfUpdate(UpdateCheck.ParseNewer("{\"tag_name\":\"v1.0.3\",\"assets\":[{\"browser_download_url\":\"https://github.com/AhmedRoza/Eqona/releases/download/v1.0.3/Eqona.exe\",\"size\":52000000}]}",new Version(1,0,2))!),"No-digest asset allowed");
            string dir=Path.Combine(root,"upd");Directory.CreateDirectory(dir);string cur=Path.Combine(dir,"app.exe"),nw=cur+".new";
            File.WriteAllBytes(cur,[(byte)'M',(byte)'Z',1]);var payload=new byte[]{(byte)'M',(byte)'Z',9,9,9};File.WriteAllBytes(nw,payload);
            string h=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload)).ToLowerInvariant();
            bool rejected=false;try{UpdateCheck.Verify(nw,good,payload.Length);}catch(InvalidDataException){rejected=true;}Check(rejected,"Bad hash accepted");
            rejected=false;try{UpdateCheck.Verify(nw,h,payload.Length+1);}catch(InvalidDataException){rejected=true;}Check(rejected,"Bad size accepted");
            UpdateCheck.Verify(nw,h,payload.Length);UpdateCheck.Swap(cur,nw);
            Check(File.ReadAllBytes(cur).SequenceEqual(payload)&&File.Exists(cur+".old")&&!File.Exists(nw),"Swap failed");
            UpdateCheck.CleanOld(cur);Check(!File.Exists(cur+".old"),"Old not cleaned");
            File.WriteAllBytes(nw,[1,2,3]);rejected=false;try{UpdateCheck.Verify(nw,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[]{1,2,3})).ToLowerInvariant(),3);}catch(InvalidDataException){rejected=true;}Check(rejected,"Non-exe accepted");
        });
        File.WriteAllText(Path.Combine(root,"test-results.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
    }
}
