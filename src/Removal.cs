using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Removal
{
    static readonly string Root = InstallFiles.Root;
    static readonly string AppFile = Path.Combine(Root,"CANCKA-Downloader.exe");
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr value);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    [STAThread] static int Main(string[] args)
    {
        if (args.Length==1 && args[0]=="/quiet") {
            try { Remove(); return 0; } catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
        }
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) {}
        Application.EnableVisualStyles();
        using (var form=new BrandWindow { Text=Language.Name+Language.T(" · Kaldır"," · Uninstall"),
            StartPosition=FormStartPosition.CenterScreen,MaximizeBox=false,MinimizeBox=false,
            Font=new Font(Language.BodyFont,10),BackColor=Color.FromArgb(242,245,241),
            ClientSize=new Size(530,240) }) {
            var body=new TableLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,ColumnCount=1,Padding=new Padding(18) };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var message=new Label { Dock=DockStyle.Fill,AutoSize=true, Text=Language.T(
                "Uygulama, bileşenleri ve ayarları bu bilgisayardan kaldırılacak. İndirdiğin şarkılar ve videolar klasörlerinde kalacak.",
                "The app, its components and settings will be removed. Your downloaded songs and videos will stay in their folders.") };
            var action=new Button { Text=Language.T("Uygulamayı kaldır","Uninstall app"),AutoSize=true,Anchor=AnchorStyles.Left,
                Padding=new Padding(10,4,10,4),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(29,95,73),ForeColor=Color.White };
            body.Controls.Add(message); body.Controls.Add(action); form.Controls.Add(body); form.AddCaption(null);
            bool busy=false,done=false;
            form.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy)e.Cancel=true;};
            action.Click+=async delegate {
                busy=true; action.Enabled=false;
                try { await Task.Run((Action)Remove); done=true; }
                catch(Exception e) { message.Text=e.Message; }
                finally { busy=false; action.Enabled=true; }
                if(done) form.Close();
            };
            Application.Run(form);
            return done ? 0 : 2;
        }
    }

    static void StopIdleApp()
    {
        using(var request=OpenExitRequest()) {
            if(request!=null) request.Set();
            foreach(var proc in Process.GetProcessesByName("CANCKA-Downloader")) using(proc) {
                try {
                    if(proc.SessionId!=Process.GetCurrentProcess().SessionId ||
                       !String.Equals(proc.MainModule.FileName,AppFile,StringComparison.OrdinalIgnoreCase)) continue;
                    if(request!=null && proc.WaitForExit(2500)) continue;
                    throw new IOException(Language.T("İndirme varsa bitmesini bekle. CANCKA tepsi menüsünden Çıkış’ı seçip tekrar dene.",
                        "Wait for downloads to finish, choose Exit in the CANCKA tray menu, then try again."));
                } catch(InvalidOperationException) { if(!proc.HasExited) throw; }
            }
        }
    }
    static EventWaitHandle OpenExitRequest()
    {
        EventWaitHandle request;
        return EventWaitHandle.TryOpenExisting(InstallFiles.ExitEvent,out request) ? request : null;
    }
    static void CheckDirectory(string path)
    {
        if(Directory.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException(Language.T("Bağlantılı klasör güvenli biçimde temizlenemedi: ","Cannot clean linked folder: ")+path);
    }
    static void RemoveEmpty(string path)
    {
        if(Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length==0) Directory.Delete(path);
    }
    // Enumerate only private engine, cache and unfinished-transfer directories. Never follow links.
    static void RemovePrivateTree(string path)
    {
        if(!Directory.Exists(path)) return;
        CheckDirectory(path);
        foreach(var sub in Directory.GetDirectories(path)) RemovePrivateTree(sub);
        foreach(var file in Directory.GetFiles(path)) File.Delete(file);
        Directory.Delete(path);
    }
    static void Remove()
    {
        using(var install=new Mutex(false,@"Local\CANCKADownloader-Install")) {
            bool acquired;
            try { acquired=install.WaitOne(0); } catch(AbandonedMutexException) { acquired=true; }
            if(!acquired) throw new IOException(Language.T("Kurulum veya kaldırma zaten açık.","Setup or removal is already running."));
            try {
                StopIdleApp();
                CheckDirectory(Path.GetDirectoryName(Root)); CheckDirectory(Root);
                var motor=Path.Combine(Root,"motor"); CheckDirectory(motor);
                var ffmpeg=Path.Combine(motor,"ffmpeg"); CheckDirectory(ffmpeg);
                var chrome=Path.Combine(Root,"Chrome"); CheckDirectory(chrome);
                RemoveTransfers();
                RemoveUpdateTemps();
                InstallFiles.ClearRetiredEngines();
                RemovePrivateTree(Path.Combine(motor,InstallFiles.Engine));
                RemovePrivateTree(Path.Combine(motor,"cache"));
                RemovePrivateTree(Path.Combine(Root,"updates"));
                if(Directory.Exists(ffmpeg)) {
                    foreach(var entry in InstallFiles.Manifest("ffmpeg.json").Keys)
                        File.Delete(Path.Combine(ffmpeg, InstallFiles.FfmpegPath(entry)));
                    File.Delete(Path.Combine(ffmpeg, InstallFiles.FfmpegArchiveExe));
                }
                RemoveEmpty(ffmpeg);
                if(Directory.Exists(motor)) foreach(var name in new[]{
                    InstallFiles.EngineArchiveExe, InstallFiles.EngineExe,
                    InstallFiles.DenoArchiveExe, InstallFiles.DenoExe })
                    File.Delete(Path.Combine(motor,name));
                // Remove any leftover versioned engine folders the clearer might have skipped while locked.
                if(Directory.Exists(motor)) foreach(var dir in Directory.GetDirectories(motor,"yt-*"))
                    try { RemovePrivateTree(dir); } catch(IOException) {} catch(UnauthorizedAccessException) {}
                RemoveEmpty(motor);
                if(Directory.Exists(chrome)) foreach (var name in new[]{"16.png","48.png","128.png","manifest.json","worker.js"})
                    File.Delete(Path.Combine(chrome,name));
                RemoveEmpty(chrome);
                if(Directory.Exists(Root)) {
                    File.Delete(AppFile); File.Delete(Path.Combine(Root,"native.json"));
                    File.Delete(Path.Combine(Root,"CANCKA-LICENSE.txt"));
                    foreach(var path in Directory.GetFiles(Root,"*.TMP"))
                        if(Regex.IsMatch(Path.GetFileName(path),@"^(CANCKA-Downloader|CANCKAMedia-Kaldir)\.exe~RF[0-9a-f]+\.TMP$",RegexOptions.IgnoreCase)) File.Delete(path);
                }
                RemovePreferences();
            } finally { install.ReleaseMutex(); }
        }
    }
    static void RemovePreferences()
    {
        var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach(var name in new[]{"CANCKA-Downloader","CANCKA - Media Downloader","CANCKA - Medya İndirme Aracı"}) {
            var path=Path.Combine(desktop,name+".lnk");
            if(File.Exists(path) && String.Equals((string)shell.CreateShortcut(path).TargetPath,AppFile,StringComparison.OrdinalIgnoreCase))
                File.Delete(path);
        }
        using(var run=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true))
            if(run!=null && String.Equals(run.GetValue("CANCKA-Downloader") as string,"\""+AppFile+"\" /startup",StringComparison.OrdinalIgnoreCase))
                run.DeleteValue("CANCKA-Downloader",false);
        const string host=@"Software\Google\Chrome\NativeMessagingHosts\com.cancka.downloader";
        if(String.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+host,"",null) as string,Path.Combine(Root,"native.json"),StringComparison.OrdinalIgnoreCase))
            Registry.CurrentUser.DeleteSubKeyTree(host,false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\CANCKA\Downloader",false);
        using(var software=Registry.CurrentUser.OpenSubKey("Software",true)) {
            bool empty;
            using(var key=software.OpenSubKey("CANCKA")) empty=key!=null && key.SubKeyCount==0 && key.ValueCount==0;
            if(empty) software.DeleteSubKey("CANCKA",false);
        }
    }
    static void RemoveTransfers()
    {
        var downloads=new Guid("374DE290-123F-4565-9164-39C4925E467B"); IntPtr value;
        Marshal.ThrowExceptionForHR(SHGetKnownFolderPath(ref downloads,0,IntPtr.Zero,out value));
        string folder;
        try { folder=Marshal.PtrToStringUni(value); } finally { Marshal.FreeCoTaskMem(value); }
        if(!Directory.Exists(folder)) return;
        foreach(var dir in Directory.GetDirectories(folder,".cancka-*"))
            if(Regex.IsMatch(Path.GetFileName(dir),@"^\.cancka-[0-9A-F]{22}-[av]$")) RemovePrivateTree(dir);
    }
    static void RemoveUpdateTemps()
    {
        foreach(var dir in Directory.GetDirectories(Path.GetTempPath(),"CANCKA-*")) {
            if(!Regex.IsMatch(Path.GetFileName(dir),@"^CANCKA-[a-f0-9]{32}$")) continue;
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0) continue;
            var exe=Path.Combine(dir,"CANCKA-Downloader-Kur.exe");
            if(!File.Exists(exe) || !String.Equals(FileVersionInfo.GetVersionInfo(exe).ProductName,"CANCKA-Downloader",StringComparison.Ordinal)) continue;
            File.Delete(exe); RemoveEmpty(dir);
        }
    }
}
