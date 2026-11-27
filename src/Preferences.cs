using System;
using Microsoft.Win32;
using System.Windows.Forms;

namespace CanckaDownloader
{
    static class Preferences
    {
        const string Key = @"HKEY_CURRENT_USER\Software\CANCKA\Downloader";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "CANCKA-Downloader";
        public static bool Get(string key, bool fallback)
        {
            var value = Registry.GetValue(Key, key, null);
            return value == null ? fallback : Object.Equals(value, 1);
        }
        public static void Set(string key, bool value) { Registry.SetValue(Key, key, value ? 1 : 0, RegistryValueKind.DWord); }
        public static bool Video { get { return Get("Video", false); } set { Set("Video", value); } }
        public static bool Startup
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(Name) != null; }
            set {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) {
                    if (value) k.SetValue(Name, "\"" + Application.ExecutablePath + "\" /startup");
                    else k.DeleteValue(Name, false);
                }
            }
        }
    }
}
