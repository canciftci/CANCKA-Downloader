using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Setup
{
    const string DenoHash = "924397800533D3EB0ED0C889B20AD70E18B970D93ACD8135BC043F425E528266";
    const string DenoZipHash = "CBA84B26E0DF5AE7F74FC66B86A95B866872A86292EBD84FA1E959927EDD93BF";
    // Pin the exact GitHub release asset (id 587699107). The upstream "latest" tag is mutable.
    const string FfmpegAssetUrl = "https://api.github.com/repos/mhogomchungu/packages/releases/assets/587699107";
    const string FfmpegZipHash = "23DA05B0380DB3BECDD519455D196F164BE5696E777125AEE91BF96367AA3223";
    static readonly string Programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
    static readonly string Root = InstallFiles.Root;
    static readonly string ChromeFolder = Path.Combine(Root, "Chrome");
    static readonly string AppFile = Path.Combine(Root, "CANCKA-Downloader.exe");
    static readonly string[] IconsAndScripts = { "16.png", "48.png", "128.png", "manifest.json", "worker.js" };

    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [STAThread]
    static int Main(string[] args)
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
        bool silent = args.Length == 1 && args[0] == "/quiet";
        int parent;
        bool tray = args.Length == 3 && args[2] == "/startup";
        bool upgrade = (args.Length == 2 || tray) && args[0] == "/update" && Int32.TryParse(args[1], out parent);
        if (upgrade)
        {
            try {
                try { using (var prior = Process.GetProcessById(Int32.Parse(args[1]))) {
                    string priorPath = null;
                    try { priorPath = prior.MainModule.FileName; }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                    if (priorPath != null &&
                        String.Equals(priorPath, AppFile, StringComparison.OrdinalIgnoreCase) &&
                        !prior.WaitForExit(15000))
                        throw new IOException(Language.T("Açık indirme penceresi kapanmadı.", "The running application did not close."));
                } } catch (ArgumentException) { }
                Install(delegate {});
                Process.Start(AppFile, tray ? "/startup" : "");
                return 0;
            } catch (Exception e) {
                if (File.Exists(AppFile)) {
                    try { Process.Start(AppFile, tray ? "/resume /startup" : "/resume"); }
                    catch (System.ComponentModel.Win32Exception) {}
                }
                if (!tray) BrandWindow.ShowDetail(null, Language.T("Güncelleme tamamlanamadı. ", "Update failed. ") + e.Message);
                return 1;
            }
        }
        if (silent)
        {
            try { Install(delegate {}); return 0; }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
        Application.EnableVisualStyles();
        using (var window = CreateSetupWindow(Screen.FromPoint(Cursor.Position).WorkingArea))
            Application.Run(window);
        return 0;
    }

    static void Ui(Form form, Action action)
    {
        if (form == null || form.IsDisposed || !form.IsHandleCreated) return;
        try { form.BeginInvoke(action); }
        catch (InvalidOperationException) { }
    }

    static Form CreateSetupWindow(Rectangle area)
    {
        var form = new BrandWindow { Font = new Font(Language.BodyFont, 10), AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96,96), StartPosition = FormStartPosition.Manual,
            MaximizeBox = false, BackColor = Color.FromArgb(242,245,241),
            Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location) };
        // Create the window on its target monitor before measuring the local DPI.
        form.Bounds = new Rectangle(area.Location, new Size(Math.Min(680,area.Width),Math.Min(400,area.Height)));
        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var page = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var languages = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(20,18,20,4) };
        var turkish = LanguageButton("Türkçe", "TR");
        var english = LanguageButton("English", "EN");
        languages.Controls.AddRange(new Control[] { turkish, english });
        var label = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(20,10,20,10) };
        var open = new Button { AutoSize = true, Anchor = AnchorStyles.Right, MinimumSize = new Size(110,40),
            Padding = new Padding(12,4,12,4), Margin = Padding.Empty, ForeColor = Color.White,
            BackColor = Color.FromArgb(29,95,73), FlatStyle = FlatStyle.Flat };
        var footer = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1,
            Padding = new Padding(20,12,20,12), BackColor = Color.White };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var credit = new Label { Text = Language.Signature, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = new Padding(0,0,8,0) };
        footer.Controls.Add(credit,0,0);
        footer.Controls.Add(open,1,0);
        foreach (Control c in new Control[] {languages, label}) {
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(c,0,page.RowStyles.Count-1);
        }
        EventHandler select = delegate {
            Language.English = english.Checked;
            form.Text = Language.Name + Language.T(" · Kurulum"," · Setup");
            label.Text = Language.T("Kurulum, ses ve video indirmek için gereken bileşenleri hazırlar.",
                "Setup prepares everything you need to download audio and video.");
            open.Text = Language.T("Kur","Install");
        };
        english.CheckedChanged += select;
        turkish.CheckedChanged += select;
        (Language.English ? english : turkish).Checked = true;
        viewport.Controls.Add(page);
        form.Controls.Add(viewport);
        form.Controls.Add(footer);
        form.AddCaption(null);
        form.Load += delegate {
            using (var graphics = form.CreateGraphics()) {
                float scale = graphics.DpiX / 96f;
                form.MinimumSize = new Size(Math.Min(area.Width,(int)(320*scale)),Math.Min(area.Height,(int)(220*scale)));
                form.Size = new Size(Math.Min(area.Width,(int)(680*scale)),Math.Min(area.Height,(int)(400*scale)));
                form.Location = new Point(area.Left+(area.Width-form.Width)/2,area.Top+(area.Height-form.Height)/2);
            }
        };
        bool busy = false, done = false;
        form.FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        };
        open.Click += async delegate {
            if (done) { Process.Start(AppFile); form.Close(); return; }
            busy = true; open.Enabled = languages.Enabled = false;
            label.Text = Language.T("Bileşenler kontrol ediliyor…", "Checking components…");
            try {
                await Task.Run(() => Install(message => Ui(form, () => label.Text = message)));
                Language.Save(Language.English);
                label.Text = Language.T("Kurulum tamamlandı. Chrome’da bir YouTube videosu açarak başlayabilirsin.",
                    "Installation complete. Open a YouTube video in Chrome to get started.");
                open.Text = Language.T("Uygulamayı aç","Open app");
                done = true;
            } catch (Exception e) { label.Text = Language.T("Kurulum tamamlanamadı. ", "Installation failed. ") + e.Message; }
            finally { busy = false; open.Enabled = true; languages.Enabled = !done; }
        };
        return form;
    }

    static RadioButton LanguageButton(string text, string name)
    {
        var button = new RadioButton { Text = text, Name = name, Appearance = Appearance.Button,
            TextAlign = ContentAlignment.MiddleCenter, FlatStyle = FlatStyle.Flat, AutoSize = true,
            Padding = new Padding(10,4,10,4), Cursor = Cursors.Hand, BackColor = Color.White,
            ForeColor = Color.FromArgb(19,56,47), Margin = new Padding(0,0,4,0) };
        button.FlatAppearance.BorderColor = Color.FromArgb(178,201,188);
        button.FlatAppearance.CheckedBackColor = Color.FromArgb(209,232,216);
        return button;
    }

    static string Hash(string file)
    {
        using (var algorithm = SHA256.Create())
        using (var data = File.OpenRead(file)) return BitConverter.ToString(algorithm.ComputeHash(data)).Replace("-", "");
    }

    static void Publish(string source, string target)
    {
        if (File.Exists(target) && Hash(source) == Hash(target)) return;
        // Stage on the destination volume, including when TEMP is redirected.
        string staged = Path.Combine(Path.GetDirectoryName(target),".cancka-" + Guid.NewGuid().ToString("N") + ".tmp");
        try {
            File.Copy(source, staged);
            for (int attempt = 0; ; attempt++) {
                try {
                    if (File.Exists(target)) File.Replace(staged, target, null);
                    else File.Move(staged, target);
                    break;
                } catch (IOException) {
                    if (attempt >= 4) throw;
                    Thread.Sleep(200);
                } catch (UnauthorizedAccessException) {
                    if (attempt >= 4) throw;
                    Thread.Sleep(200);
                }
            }
        } finally { if (File.Exists(staged)) try { File.Delete(staged); } catch (IOException) {} catch (UnauthorizedAccessException) {} }
    }

    static ZipArchiveEntry RequireEntry(ZipArchive archive, string name)
    {
        var entry = archive.GetEntry(name);
        if (entry == null)
            throw new InvalidDataException(Language.T("Arşivde beklenen dosya yok: ", "Archive is missing expected file: ") + name);
        return entry;
    }

    static void Download(string url, string dest, bool githubAsset = false)
    {
        using (var web = new WebClient())
        {
            web.Headers[HttpRequestHeader.UserAgent] = "CANCKA-Downloader/1.0";
            if (githubAsset) web.Headers[HttpRequestHeader.Accept] = "application/octet-stream";
            web.DownloadFile(url, dest);
        }
    }

    static void Runtime(string archiveName, string installedName, string expected, string url, string zipHash, string temp, Action<string> progress)
    {
        string dest = Path.Combine(Root, "motor", installedName);
        bool deno = archiveName == InstallFiles.DenoArchiveExe;
        if (deno) {
            if (InstallFiles.DenoBinaryReady(dest, expected, Hash)) return;
        } else if (File.Exists(dest) && Hash(dest) == expected) return;
        foreach (string previous in new[] { "Media Downloader - Orijinal Ses", "CANCKA-Media" })
        {
            string local = Path.Combine(Programs, previous, "local", "bin", archiveName);
            if (File.Exists(local) && Hash(local) == expected) {
                Publish(local, dest);
                if (deno) InstallFiles.BrandDenoBinary(dest);
                return;
            }
        }
        progress(Language.T("CANCKA Media bileşenleri hazırlanıyor…", "Preparing CANCKA Media components…"));
        var binary = Path.Combine(temp, archiveName);
        var asset = zipHash == null ? binary : binary + ".zip";
        Download(url, asset);
        if (zipHash != null)
        {
            if (Hash(asset) != zipHash) throw new InvalidDataException(Language.T("Arşiv doğrulanamadı.", "Archive verification failed."));
            using (var archive = ZipFile.OpenRead(asset)) RequireEntry(archive, archiveName).ExtractToFile(binary);
        }
        if (Hash(binary) != expected) throw new InvalidDataException(installedName + Language.T(" doğrulanamadı.", " could not be verified."));
        if (deno) InstallFiles.BrandDenoBinary(binary);
        Publish(binary, dest);
    }

    static void Resource(string resource, string target, string temp)
    {
        var file = Path.Combine(temp, resource);
        using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using (var bytes = File.Create(file)) source.CopyTo(bytes);
        Publish(file, target);
    }

    static void Engine(string temp, Action<string> progress)
    {
        const string archiveHash = "93FACD6CE5A55BB91AF44F1B205F5E50D642EDC5B11BC39CAC2BA097D750CD1D";
        var dest = Path.Combine(Root,"motor",InstallFiles.Engine);
        var files = InstallFiles.Manifest("engine.json");
        bool valid = true;
        foreach (var entry in files) {
            var path = Path.Combine(dest, InstallFiles.EnginePath(entry.Key));
            if (entry.Key == InstallFiles.EngineArchiveExe) {
                if (!InstallFiles.EngineBinaryReady(path, entry.Value, Hash)) { valid = false; break; }
            } else if (!File.Exists(path) || Hash(path) != entry.Value) { valid = false; break; }
        }
        if (valid) {
            InstallFiles.ConcealEngineInternals(dest);
            return;
        }
        progress(Language.T("CANCKA Media indirme motoru hazırlanıyor…","Preparing the CANCKA Media download engine…"));
        string zip = Path.Combine(temp,"engine.zip");
        Download("https://github.com/yt-dlp/yt-dlp-nightly-builds/releases/download/2026.11.24.232653/yt-dlp_win.zip", zip);
        if (Hash(zip) != archiveHash) throw new InvalidDataException(Language.T("Motor arşivi doğrulanamadı.","Engine archive verification failed."));
        using(var archive=ZipFile.OpenRead(zip)) {
            foreach(var entry in files) {
                string installed = InstallFiles.EnginePath(entry.Key);
                string staged=Path.Combine(temp,"engine",installed), target=Path.Combine(dest,installed);
                Directory.CreateDirectory(Path.GetDirectoryName(staged));
                RequireEntry(archive, entry.Key).ExtractToFile(staged);
                if(Hash(staged)!=entry.Value) throw new InvalidDataException(entry.Key);
                if (entry.Key == InstallFiles.EngineArchiveExe) InstallFiles.BrandEngineBinary(staged);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                Publish(staged,target);
            }
        }
        try { File.Delete(Path.Combine(dest, InstallFiles.EngineArchiveExe)); }
        catch (IOException) {} catch (UnauthorizedAccessException) {}
        InstallFiles.ConcealEngineInternals(dest);
    }

    static void Ffmpeg(string temp, Action<string> progress)
    {
        string dest = Directory.CreateDirectory(Path.Combine(Root, "motor", "ffmpeg")).FullName;
        Dictionary<string,string> files;
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("ffmpeg.json")))
            files = new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(reader.ReadToEnd());
        string[] locations = { dest, Path.Combine(Programs, "Media Downloader - Orijinal Ses", "local", "bin", "ffmpeg-n9.0-win64-gpl-shared", "bin"),
            Path.Combine(Programs, "CANCKA-Media", "local", "bin", "ffmpeg-n9.0-win64-gpl-shared", "bin") };
        foreach (var folder in locations)
        {
            bool valid = true;
            foreach (var entry in files) {
                var path = Path.Combine(folder == dest ? dest : folder, folder == dest ? InstallFiles.FfmpegPath(entry.Key) : entry.Key);
                if (!File.Exists(path) || Hash(path) != entry.Value) { valid = false; break; }
            }
            if (!valid) continue;
            if (folder != dest) foreach (var name in files.Keys)
                Publish(Path.Combine(folder, name), Path.Combine(dest, InstallFiles.FfmpegPath(name)));
            try { File.Delete(Path.Combine(dest, InstallFiles.FfmpegArchiveExe)); }
            catch (IOException) {} catch (UnauthorizedAccessException) {}
            return;
        }
        progress(Language.T("Video birleştirme bileşeni indiriliyor…", "Downloading the media merging component…"));
        string zip = Path.Combine(temp, "ffmpeg.zip");
        Download(FfmpegAssetUrl, zip, githubAsset: true);
        if (Hash(zip) != FfmpegZipHash) throw new InvalidDataException(Language.T("FFmpeg arşivi doğrulanamadı.", "FFmpeg archive verification failed."));
        using (var archive = ZipFile.OpenRead(zip))
        {
            foreach (var entry in files) {
                var installed = InstallFiles.FfmpegPath(entry.Key);
                var file = Path.Combine(temp, installed);
                RequireEntry(archive, "ffmpeg-n9.0-win64-gpl-shared/bin/" + entry.Key).ExtractToFile(file);
                if (Hash(file) != entry.Value) throw new InvalidDataException(entry.Key + Language.T(" doğrulanamadı.", " could not be verified."));
                Publish(file, Path.Combine(dest, installed));
            }
        }
        try { File.Delete(Path.Combine(dest, InstallFiles.FfmpegArchiveExe)); }
        catch (IOException) {} catch (UnauthorizedAccessException) {}
    }

    static void RemoveOldExtension()
    {
        const string hosts = @"Software\Google\Chrome\NativeMessagingHosts";
        const string name = "com.cancka.downloader";
        var manifest = Path.Combine(Root, "native.json");
        using (var parent = Registry.CurrentUser.OpenSubKey(hosts, true))
        {
            if (parent != null) {
                bool ours;
                using (var key = parent.OpenSubKey(name))
                    ours = key != null && String.Equals(key.GetValue("") as string, manifest, StringComparison.OrdinalIgnoreCase);
                if (ours) parent.DeleteSubKey(name, false);
            }
        }
        if (File.Exists(manifest)) File.Delete(manifest);
        if (!Directory.Exists(ChromeFolder) || (File.GetAttributes(ChromeFolder) & FileAttributes.ReparsePoint) != 0) return;
        foreach (var file in IconsAndScripts) File.Delete(Path.Combine(ChromeFolder, file));
        if (Directory.GetFileSystemEntries(ChromeFolder).Length == 0) Directory.Delete(ChromeFolder);
    }

    static void Install(Action<string> progress)
    {
        if (!Environment.Is64BitOperatingSystem) throw new PlatformNotSupportedException(Language.T("64 bit Windows gerekiyor.", "64-bit Windows is required."));
        bool acquired;
        using (var gate = new Mutex(true, @"Local\CANCKADownloader-Install", out acquired))
        {
            if (!acquired) throw new InvalidOperationException(Language.T("Kurulum zaten açık.", "Setup is already running."));
            Mutex removing;
            if(Mutex.TryOpenExisting(InstallFiles.RemoveGate,out removing)) {
                removing.Dispose();
                throw new IOException(Language.T("Kaldırma işlemi sürüyor.","Uninstall is in progress."));
            }
            string temp = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cancka-" + Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                Directory.CreateDirectory(Path.Combine(Root, "motor"));
                string engineTemp = Directory.CreateDirectory(Path.Combine(temp, "engine-dl")).FullName;
                string denoTemp = Directory.CreateDirectory(Path.Combine(temp, "deno-dl")).FullName;
                string ffmpegTemp = Directory.CreateDirectory(Path.Combine(temp, "ffmpeg-dl")).FullName;
                var progressLock = new object();
                Action<string> safeProgress = message => { lock (progressLock) progress(message); };
                Task.WaitAll(
                    Task.Run(() => Engine(engineTemp, safeProgress)),
                    Task.Run(() => Runtime(InstallFiles.DenoArchiveExe, InstallFiles.DenoExe, DenoHash, "https://github.com/denoland/deno/releases/download/v2.9.8/deno-x86_64-pc-windows-msvc.zip", DenoZipHash, denoTemp, safeProgress)),
                    Task.Run(() => Ffmpeg(ffmpegTemp, safeProgress)));
                InstallFiles.ClearRetiredEngines();
                Resource("remove.exe", Path.Combine(Root,InstallFiles.RemoveExe), temp);
                Resource("license.txt", Path.Combine(Root,"CANCKA-LICENSE.txt"), temp);
                Resource("app.exe", AppFile, temp);
                RemoveOldExtension();
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic shortcut = shell.CreateShortcut(Path.Combine(desktop, Language.Name + ".lnk"));
                shortcut.TargetPath = AppFile;
                shortcut.WorkingDirectory = Root;
                shortcut.Description = Language.Signature;
                shortcut.Save();
                InstallFiles.Register();
                foreach (var name in new[] { "CANCKA-Downloader", "CANCKA - Media Downloader", "CANCKA - Medya İndirme Aracı" }) {
                    var old = Path.Combine(desktop, name + ".lnk");
                    if (name == Language.Name || !File.Exists(old)) continue;
                    dynamic existing = shell.CreateShortcut(old);
                    if (String.Equals((string)existing.TargetPath, AppFile, StringComparison.OrdinalIgnoreCase)) File.Delete(old);
                }
            }
            finally { Directory.Delete(temp, true); }
        }
    }
}
