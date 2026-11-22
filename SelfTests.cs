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
        byte[]? baseIcon=null;string? created=null;
        foreach(string ext in new[]{"png","jpg","webp","ico"})Test("convert_"+ext,()=>
        {
            byte[] ico=ImageConverter.ToIcon(Path.Combine(root,"fixtures","sample."+ext));ImageConverter.ValidateIco(ico);
            File.WriteAllBytes(Path.Combine(root,"converted-"+ext+".ico"),ico);baseIcon??=ico;
            if(ext!="ico")Check(BitConverter.ToUInt16(ico,4)==7,"Expected seven ICO sizes including 256px");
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
        File.WriteAllText(Path.Combine(root,"test-results.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
    }
}
