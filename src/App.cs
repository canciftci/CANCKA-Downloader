using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CanckaDownloader
{
    internal static class App
    {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [STAThread]
        static int Main(string[] args)
        {
            bool startup = args.Length == 1 && args[0] == "/startup";
            if (args.Length > 0 && !startup)
                return 2;
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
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

    }
}
