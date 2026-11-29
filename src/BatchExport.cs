namespace FolderIcon;
public static class BatchExport
{
    public static readonly string[] ImageExtensions=[".png",".jpg",".jpeg",".webp",".ico"];
        // Default place for the result: right beside the folder that was converted.
    public static string DefaultDestination(string source){var full=Path.GetFullPath(source).TrimEnd('\\','/');return Path.GetDirectoryName(full)??full;}
    public static (string folder,int count,List<string> errors) Run(string source,string destination,ImageFit fit)
    {
        if(!Directory.Exists(source)||!Directory.Exists(destination))throw new DirectoryNotFoundException();
        var files=Directory.GetFiles(source).Where(f=>ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f=>f).ToArray();
        if(files.Length==0)throw new InvalidDataException("No supported images in this folder. Subfolders are not included.");
        string baseName=FolderEngine.SafeName(Path.GetFileName(Path.GetFullPath(source).TrimEnd('\\','/')))+" icons";
        string target=Path.Combine(destination,baseName);
        for(int n=2;Directory.Exists(target)||File.Exists(target);n++)target=Path.Combine(destination,$"{baseName} ({n})");
        Directory.CreateDirectory(target);
        int count=0;var errors=new List<string>();
        foreach(string file in files)
        {
            try
            {
                byte[] ico=ImageConverter.ToIcon(file,fit);string name=Path.GetFileNameWithoutExtension(file);string output=Path.Combine(target,name+".ico");
                for(int i=2;File.Exists(output);i++)output=Path.Combine(target,$"{name} ({i}).ico");
                using var stream=new FileStream(output,FileMode.CreateNew,FileAccess.Write);stream.Write(ico);count++;
            }
            catch(Exception e){errors.Add(Path.GetFileName(file)+": "+e.Message);}
        }
        return(target,count,errors);
    }
}
