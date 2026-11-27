using System;
using System.Drawing;
using Microsoft.Win32;

internal static class Language
{
    const string Key = @"HKEY_CURRENT_USER\Software\CANCKA\Downloader";
    public static bool English = Registry.GetValue(Key, "Language", "tr") as string == "en";
    public const string Signature = "Developed by Can Çiftçi";
    public static string Name { get { return "CANCKA - " + Product; } }
    public static string Product { get { return T("Medya İndirme Aracı", "Media Downloader"); } }
    public static string T(string tr, string en) { return English ? en : tr; }
    public static void Save(bool english) { Registry.SetValue(Key, "Language", english ? "en" : "tr"); }

    public static readonly string BodyFont = Installed("Segoe UI Variable Text", "Segoe UI");
    public static readonly string HeadingFont = Installed("Segoe UI Variable Display Semib", "Segoe UI Semibold");
    static string Installed(string preferred, string fallback)
    {
        using (var probe = new Font(preferred, 10))
            return String.Equals(probe.Name, preferred, StringComparison.OrdinalIgnoreCase) ? preferred : fallback;
    }
}
