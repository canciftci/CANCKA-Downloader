using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

internal static class InstallFiles
{
    public const string ProductKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CANCKA-Downloader";
    public const string RemoveExe = "CANCKAMedia-Kaldir.exe";
    public const string Engine = "yt-2026.11.24.232653";
    public const string RemoveGate = @"Local\CANCKADownloader-Removing";
    public const string ExitEvent = @"Local\CANCKADownloader-ExitIfIdle";
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","CANCKA-Downloader");
    public static Dictionary<string,string> Manifest(string name)
    {
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
            return new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(reader.ReadToEnd());
    }
    // The singleton has been acquired, so the previous app can no longer start this engine.
    public static void RetireSingleFileEngine()
    {
        var dir=Path.Combine(Root,"motor");
        var old=Path.Combine(dir,"yt-dlp.exe");
        try {
            if(!File.Exists(old) || !File.Exists(Path.Combine(dir,Engine,"yt-dlp.exe"))) return;
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var stream=File.OpenRead(old))
                if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!="8C794D80C1BE71CC70108CD3E02DE6288B92C8C64E961EDDE96BA3FED4B6F8B0") return;
            File.Delete(old);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    public static void ClearUpdateCache()
    {
        var updates = Path.Combine(Root, "updates");
        if (!Directory.Exists(updates)) return;
        try {
            if ((File.GetAttributes(updates) & FileAttributes.ReparsePoint) != 0) return;
        } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
        foreach (var dir in Directory.GetDirectories(updates)) {
            try {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) continue;
                Directory.Delete(dir, true);
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
        try {
            if (Directory.GetFileSystemEntries(updates).Length == 0) Directory.Delete(updates);
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
    }
    public static void ClearRetiredEngines()
    {
        var motor = Path.Combine(Root, "motor");
        if (!Directory.Exists(motor)) return;
        try {
            if ((File.GetAttributes(motor) & FileAttributes.ReparsePoint) != 0) return;
        } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
        foreach (var dir in Directory.GetDirectories(motor)) {
            var name = Path.GetFileName(dir);
            if (!Regex.IsMatch(name, @"^yt-", RegexOptions.IgnoreCase) ||
                String.Equals(name, Engine, StringComparison.OrdinalIgnoreCase)) continue;
            try {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) continue;
                Directory.Delete(dir, true);
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
    }
    public static void Register()
    {
        using(var key=Registry.CurrentUser.CreateSubKey(ProductKey)) {
            var v=Assembly.GetExecutingAssembly().GetName().Version;
            key.SetValue("DisplayVersion",v.ToString(3));
            key.SetValue("Publisher","Can Çiftçi");
            key.SetValue("InstallLocation",Root);
            key.SetValue("DisplayIcon",Path.Combine(Root,"CANCKA-Downloader.exe"));
            key.SetValue("UninstallString","\"" + Path.Combine(Root,RemoveExe) + "\"");
            key.SetValue("QuietUninstallString","\"" + Path.Combine(Root,RemoveExe) + "\" /quiet");
            key.SetValue("NoModify",1);
            key.SetValue("NoRepair",1);
            key.SetValue("DisplayName",Language.Name);
        }
    }
}
