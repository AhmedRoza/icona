using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Win32;

namespace FolderIcon;

// Opt-in Explorer context menu (per-user, no admin) and GitHub release update check.
public static class ExplorerMenu
{
    // Everything lives under HKEY_CURRENT_USER\Software\Classes, so no admin rights are needed and other users are not affected.
    public const string KeyPath = @"Software\Classes\Directory\shell\FolderIconAyqona";
    public const string VideoKeyName = "FolderIconAyqona";
    public static string[] VideoExtensions => VideoFolder.Extensions;
    public static string VideoKeyPath(string ext) => @"Software\Classes\SystemFileAssociations\" + ext + @"\shell\" + VideoKeyName;
    public static string Command(string exe) => "\"" + exe + "\" --folder \"%1\"";
    public static string VideoCommand(string exe) => "\"" + exe + "\" --video \"%1\"";
    public static bool IsEnabled(RegistryKey? root = null, string keyPath = KeyPath)
    {
        using var key = (root ?? Registry.CurrentUser).OpenSubKey(keyPath + @"\command");
        return key?.GetValue(null) is string;
    }
    public static string? RegisteredCommand(RegistryKey? root = null, string keyPath = KeyPath)
    {
        using var key = (root ?? Registry.CurrentUser).OpenSubKey(keyPath + @"\command");
        return key?.GetValue(null) as string;
    }
    public static void Enable(string exe, string label, RegistryKey? root = null, string keyPath = KeyPath)
    {
        var r = root ?? Registry.CurrentUser;
        using (var key = r.CreateSubKey(keyPath))
        {
            key.SetValue(null, label); key.SetValue("Icon", "\"" + exe + "\"");
            using var cmd = key.CreateSubKey("command"); cmd.SetValue(null, Command(exe));
        }
        if (keyPath != KeyPath) return;
        foreach (string ext in VideoExtensions)
        {
            using var key = r.CreateSubKey(VideoKeyPath(ext));
            key.SetValue(null, label); key.SetValue("Icon", "\"" + exe + "\"");
            using var cmd = key.CreateSubKey("command"); cmd.SetValue(null, VideoCommand(exe));
        }
    }
    // Removes every key Enable wrote. An empty "shell" key that icona created for a video type is not left behind either.
    public static void Disable(RegistryKey? root = null, string keyPath = KeyPath)
    {
        var r = root ?? Registry.CurrentUser;
        r.DeleteSubKeyTree(keyPath, false);
        if (keyPath != KeyPath) return;
        foreach (string ext in VideoExtensions)
        {
            r.DeleteSubKeyTree(VideoKeyPath(ext), false);
            string shell = @"Software\Classes\SystemFileAssociations\" + ext + @"\shell", assoc = @"Software\Classes\SystemFileAssociations\" + ext;
            foreach (string k in new[] { shell, assoc })
                using (var sub = r.OpenSubKey(k)) { if (sub == null) continue; if (sub.SubKeyCount > 0 || sub.ValueCount > 0) break; r.DeleteSubKey(k, false); }
        }
    }
}

public sealed record UpdateInfo(Version version, string url, string? assetUrl, string? sha256, long size);

public static class UpdateCheck
{
    public const string Api = "https://api.github.com/repos/AhmedRoza/icona/releases/latest";
    const string Prefix = "https://github.com/AhmedRoza/icona/";
    public static UpdateInfo? ParseNewer(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        string tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
        string url = doc.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() ?? "" : "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) return null;
        if (!url.StartsWith(Prefix)) url = Prefix + "releases/latest";
        if (latest <= current) return null;
        string? asset = null, sha = null; long size = 0;
        if (doc.RootElement.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            foreach (var a in assets.EnumerateArray())
            {
                string? dl = a.TryGetProperty("browser_download_url", out var d) ? d.GetString() : null;
                if (dl == null || !dl.StartsWith(Prefix + "releases/download/") || !dl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                asset = dl; size = a.TryGetProperty("size", out var sz) ? sz.GetInt64() : 0;
                string? dg = a.TryGetProperty("digest", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString() : null;
                if (dg != null && dg.StartsWith("sha256:") && dg.Length == 71) sha = dg[7..].ToLowerInvariant();
                break;
            }
        return new UpdateInfo(latest, url, asset, sha, size);
    }
    public static async Task<UpdateInfo?> QueryAsync(Version current)
    {
        using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(8)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("icona-UpdateCheck");
        return ParseNewer(await http.GetStringAsync(Api),current);
    }
    public static async Task<UpdateInfo?> CheckAsync(Version current)
    {
        try{return await QueryAsync(current);}catch{return null;}
    }
    public static bool CanSelfUpdate(UpdateInfo i) => i.assetUrl != null && i.sha256 != null && i.size > 1_000_000;

    // Downloads next to the running exe, verifies size, SHA-256 and the Windows executable header. Returns the verified file.
    public static async Task<string> DownloadVerifiedAsync(UpdateInfo info, string exePath)
    {
        if (!CanSelfUpdate(info)) throw new InvalidOperationException("This release has no verifiable download.");
        string temp = exePath + ".new";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("icona-UpdateCheck");
            using var resp = await http.GetAsync(info.assetUrl, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            await using (var src = await resp.Content.ReadAsStreamAsync())
            await using (var dst = File.Create(temp)) await src.CopyToAsync(dst);
            Verify(temp, info.sha256!, info.size);
            return temp;
        }
        catch { try { File.Delete(temp); } catch { } throw; }
    }
    public static void Verify(string file, string sha256, long size)
    {
        var fi = new FileInfo(file);
        if (fi.Length != size) throw new InvalidDataException("Downloaded size does not match the release.");
        using var fs = File.OpenRead(file);
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fs)).ToLowerInvariant();
        if (hash != sha256) throw new InvalidDataException("Downloaded file failed the SHA-256 check.");
        fs.Position = 0; int a = fs.ReadByte(), b = fs.ReadByte();
        if (a != 'M' || b != 'Z') throw new InvalidDataException("Downloaded file is not a Windows program.");
    }
    // A running exe can be renamed on Windows but not overwritten: move it aside, put the new one in place, roll back on failure.
    public static void Swap(string current, string verifiedNew)
    {
        string old = current + ".old";
        if (File.Exists(old)) File.Delete(old);
        File.Move(current, old);
        try { File.Move(verifiedNew, current); }
        catch { File.Move(old, current); throw; }
    }
    public static void CleanOld(string current) { try { File.Delete(current + ".old"); } catch { } }
}
