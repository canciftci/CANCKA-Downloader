using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace CanckaDownloader
{
    internal static class App
    {
        const string Origin = "chrome-extension://jabgpmbbojbpnddjileghfhmcgjecmno/";
        [STAThread]
        static int Main(string[] args)
        {
            bool startup = args.Length == 1 && args[0] == "/startup";
            if (args.Length > 0 && !startup)
                return args[0] == Origin ? NativeRequest() : 2;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CANCKADownloader-Show", out first))
            {
                if (!first) { show.Set(); return 0; }
                using (var window = new MainWindow(startup))
                {
                    var handle = window.Handle;
                    var listener = ThreadPool.RegisterWaitForSingleObject(show, delegate {
                        try { window.BeginInvoke(new Action(window.Restore)); }
                        catch (InvalidOperationException) { }
                    }, null, -1, false);
                    try { Application.Run(window); }
                    finally { listener.Unregister(null); }
                }
            }
            return 0;
        }

        static int NativeRequest()
        {
            var json = new JavaScriptSerializer();
            object result;
            try
            {
                using (var input = new BinaryReader(Console.OpenStandardInput()))
                {
                    int size = input.ReadInt32();
                    if (size < 2 || size > 8192) throw new InvalidDataException("Geçersiz mesaj.");
                    byte[] bytes = input.ReadBytes(size);
                    if (bytes.Length != size) throw new EndOfStreamException();
                    var message = json.Deserialize<Dictionary<string,string>>(Encoding.UTF8.GetString(bytes));
                    string action;
                    message.TryGetValue("action", out action);
                    if (action == "installed")
                    {
                        ChromeSetup.NotifyInstalled();
                        result = new { ok = true, version = Updates.VersionName };
                    }
                    else if (action == "open")
                    {
                        System.Diagnostics.Process.Start(Application.ExecutablePath);
                        result = new { ok = true, version = Updates.VersionName };
                    }
                    else if (action == "mode")
                    {
                        string mode = message["mode"];
                        if (mode != "video" && mode != "audio") throw new InvalidDataException("Geçersiz seçim.");
                        Preferences.Video = mode == "video";
                        result = new { ok = true, mode = mode, version = Updates.VersionName };
                    }
                    else {
                        bool video = Preferences.Video;
                        var file = Audio.Download(message["url"], video);
                        result = new { ok = true, name = Path.GetFileName(file), mode = video ? "video" : "audio", version = Updates.VersionName };
                    }
                }
            }
            catch (Exception e) { result = new { ok = false, error = e.Message }; }
            try
            {
                byte[] response = Encoding.UTF8.GetBytes(json.Serialize(result));
                using (var writer = new BinaryWriter(Console.OpenStandardOutput()))
                { writer.Write(response.Length); writer.Write(response); }
            }
            catch (IOException) { return 1; }
            return 0;
        }
    }
}
