using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

internal static class InstallFiles
{
    public const string ProductKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CANCKA-Downloader";
    public const string RemoveExe = "CANCKAMedia-Kaldir.exe";
    public const string Engine = "yt-2026.11.24.232653";
    // Installed names shown in Task Manager / firewall prompts (never upstream Python tooling names).
    public const string EngineArchiveExe = "yt-dlp.exe";
    public const string EngineExe = "CANCKA-Motor.exe";
    public const string DenoArchiveExe = "deno.exe";
    public const string DenoExe = "CANCKA-JS.exe";
    public const string FfmpegArchiveExe = "ffmpeg.exe";
    public const string FfmpegExe = "CANCKA-Mux.exe";
    public static string FfmpegPath(string archivePath)
    {
        return archivePath == FfmpegArchiveExe ? FfmpegExe : archivePath;
    }
    public const string RemoveGate = @"Local\CANCKADownloader-Removing";
    public const string ExitEvent = @"Local\CANCKADownloader-ExitIfIdle";
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","CANCKA-Downloader");
    public static Dictionary<string,string> Manifest(string name)
    {
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
            return new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(reader.ReadToEnd());
    }
    public static string EnginePath(string archivePath)
    {
        return archivePath == EngineArchiveExe ? EngineExe : archivePath;
    }
    // Same-length UTF-16 replacements so PE layout stays valid (Task Manager / Properties).
    static readonly string[][] EngineBrandPairs = {
        new[] { " on Python 3.14.10", " · CANCKA Motor   " },
        new[] { "yt-dlp Command Line Interface", "CANCKA Media download engine " },
        new[] { "https://github.com/yt-dlp", "CANCKA Media local engine" },
        new[] { "yt-dlp.exe", "CANCKA.exe" },
        new[] { "yt-dlp", "CANCKA" }
    };
    static readonly string[][] DenoBrandPairs = {
        new[] { "Deno: A secure runtime for JavaScript and TypeScript", "CANCKA JavaScript runtime for media downloads       " },
        new[] { "deno.exe", "CANCK.js" },
        new[] { "Deno", "JSRT" }
    };
    public static void BrandEngineBinary(string file)
    {
        foreach (var pair in EngineBrandPairs) ReplaceUtf16(file, pair[0], pair[1]);
    }
    public static void BrandDenoBinary(string file)
    {
        foreach (var pair in DenoBrandPairs) ReplaceUtf16(file, pair[0], pair[1]);
    }
    public static bool DenoBinaryReady(string path, string archiveHash, Func<string,string> hash)
    {
        if (!File.Exists(path)) return false;
        if (hash(path) == archiveHash) {
            BrandDenoBinary(path);
            return true;
        }
        return IsBrandedDeno(path);
    }
    static bool IsBrandedDeno(string path)
    {
        try {
            var data = File.ReadAllBytes(path);
            return IndexOf(data, Encoding.Unicode.GetBytes(DenoBrandPairs[0][1])) >= 0 &&
                IndexOf(data, Encoding.Unicode.GetBytes(DenoBrandPairs[0][0])) < 0;
        } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }
    public static bool EngineBinaryReady(string path, string archiveHash, Func<string,string> hash)
    {
        if (!File.Exists(path)) return false;
        if (hash(path) == archiveHash) {
            BrandEngineBinary(path);
            return true;
        }
        return IsBrandedEngine(path);
    }
    static bool IsBrandedEngine(string path)
    {
        try {
            var data = File.ReadAllBytes(path);
            return IndexOf(data, Encoding.Unicode.GetBytes(EngineBrandPairs[0][1])) >= 0 &&
                IndexOf(data, Encoding.Unicode.GetBytes(EngineBrandPairs[0][0])) < 0 &&
                IndexOf(data, Encoding.Unicode.GetBytes("yt-dlp")) < 0;
        } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }
    static int IndexOf(byte[] data, byte[] needle)
    {
        for (int i = 0; i <= data.Length - needle.Length; i++) {
            bool match = true;
            for (int j = 0; j < needle.Length; j++) if (data[i + j] != needle[j]) { match = false; break; }
            if (match) return i;
        }
        return -1;
    }
    static void ReplaceUtf16(string file, string from, string to)
    {
        if (from.Length != to.Length) throw new ArgumentException("Branding strings must be the same length.");
        var data = File.ReadAllBytes(file);
        var needle = Encoding.Unicode.GetBytes(from);
        var replace = Encoding.Unicode.GetBytes(to);
        bool changed = false;
        for (int i = 0; i <= data.Length - needle.Length; i++) {
            bool match = true;
            for (int j = 0; j < needle.Length; j++) if (data[i + j] != needle[j]) { match = false; break; }
            if (!match) continue;
            Buffer.BlockCopy(replace, 0, data, i, replace.Length);
            changed = true;
            i += needle.Length - 1;
        }
        if (changed) File.WriteAllBytes(file, data);
    }
    public static void ConcealEngineInternals(string engineDir)
    {
        var internalDir = Path.Combine(engineDir, "_internal");
        if (!Directory.Exists(internalDir)) return;
        try {
            var attrs = File.GetAttributes(internalDir);
            File.SetAttributes(internalDir, attrs | FileAttributes.Hidden | FileAttributes.System);
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
        try {
            foreach (var dll in Directory.GetFiles(internalDir, "python*.dll")) {
                try { File.SetAttributes(dll, File.GetAttributes(dll) | FileAttributes.Hidden | FileAttributes.System); }
                catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
    }
    // The singleton has been acquired, so the previous app can no longer start this engine.
    public static void RetireSingleFileEngine()
    {
        var dir = Path.Combine(Root, "motor");
        var branded = Path.Combine(dir, Engine, EngineExe);
        foreach (var old in new[] {
            Path.Combine(dir, EngineArchiveExe),
            Path.Combine(dir, Engine, EngineArchiveExe)
        }) {
            try {
                if (File.Exists(old) && File.Exists(branded)) File.Delete(old);
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
        try {
            var legacyDeno = Path.Combine(dir, DenoArchiveExe);
            if (File.Exists(legacyDeno) && File.Exists(Path.Combine(dir, DenoExe))) File.Delete(legacyDeno);
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
        try {
            var ffmpegDir = Path.Combine(dir, "ffmpeg");
            var brandedMux = Path.Combine(ffmpegDir, FfmpegExe);
            var legacyMux = Path.Combine(ffmpegDir, FfmpegArchiveExe);
            if (File.Exists(legacyMux) && File.Exists(brandedMux)) File.Delete(legacyMux);
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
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
