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
            bool resume = args.Length > 0 && args[0] == "/resume";
            bool startup = (args.Length == 1 && args[0] == "/startup") ||
                (resume && args.Length == 2 && args[1] == "/startup");
            if (args.Length > 0 && !startup && !(resume && args.Length == 1))
                return 2;
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
            Mutex removing;
            if (Mutex.TryOpenExisting(InstallFiles.RemoveGate,out removing)) { removing.Dispose(); return 0; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CANCKADownloader-Show", out first))
            {
                if (!first) { show.Set(); return 0; }
                InstallFiles.RetireSingleFileEngine();
                InstallFiles.ClearRetiredEngines();
                InstallFiles.ClearUpdateCache();
                InstallFiles.ConcealEngineInternals(
                    System.IO.Path.Combine(InstallFiles.Root, "motor", InstallFiles.Engine));
                using (var window = new MainWindow(startup, resume))
                {
                    var handle = window.Handle;
                    var listener = ThreadPool.RegisterWaitForSingleObject(show, delegate {
                        try { if (!window.IsDisposed && window.IsHandleCreated) window.BeginInvoke(new Action(window.Restore)); }
                        catch (InvalidOperationException) { }
                    }, null, -1, false);
                    using (var request = new EventWaitHandle(false,EventResetMode.AutoReset,InstallFiles.ExitEvent)) {
                        var stop = ThreadPool.RegisterWaitForSingleObject(request,delegate {
                            try { if (!window.IsDisposed && window.IsHandleCreated) window.BeginInvoke(new Action(window.ExitIfIdle)); }
                            catch (InvalidOperationException) { }
                        },null,-1,false);
                        try { Application.Run(window); }
                        finally { stop.Unregister(null); listener.Unregister(null); }
                    }
                }
            }
            return 0;
        }

    }
}
