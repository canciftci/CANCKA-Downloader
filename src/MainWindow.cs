using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CanckaDownloader
{
    sealed class PasteField : TextBox
    {
        public event Action Pasted;
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V) || keyData == (Keys.Shift | Keys.Insert))
            {
                Paste();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg == 0x302 && Pasted != null) BeginInvoke(Pasted);
        }
    }

    sealed class MainWindow : Form
    {
        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        const string Prefs = @"HKEY_CURRENT_USER\Software\CANCKA\Downloader";
        readonly PasteField field = new PasteField();
        readonly CheckBox monitor = new CheckBox();
        readonly ListBox history = new ListBox();
        readonly Button reveal = new Button();
        readonly Label status = new Label();
        readonly NotifyIcon tray;
        readonly BrowserOverlay overlay;
        readonly DownloadNotice notice = new DownloadNotice();
        sealed class Job { public string Id; public bool Video; public string Key { get { return Id + (Video ? "-v" : "-a"); } } }
        readonly Queue<Job> queue = new Queue<Job>();
        readonly HashSet<string> pending = new HashSet<string>();
        readonly RadioButton audioMode = new RadioButton { Text = "Ses" };
        readonly RadioButton videoMode = new RadioButton { Text = "Video + ses" };
        readonly Button update = new Button { Text = "Güncellemeyi denetle" };
        readonly Timer updateTimer = new Timer { Interval = 6 * 60 * 60 * 1000 };
        bool running, exiting, listening, refreshingMode, updating;

        public MainWindow(bool startup)
        {
            overlay = new BrowserOverlay(Submit, ChromeAddress.GetForegroundWindow);
            Text = "CANCKA-Downloader";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10);
            BackColor = Color.FromArgb(247, 249, 246);
            ClientSize = new Size(592, 405);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            var title = new Label { Text = "CANCKA-Downloader", AutoSize = true, Font = new Font("Segoe UI Semibold", 21), Location = new Point(20, 14) };
            status.Text = "YouTube bağlantısını yapıştırınca indirme başlar.";
            status.SetBounds(24, 65, 548, 36);
            field.SetBounds(24, 106, 416, 32);
            var paste = new Button { Text = "Yapıştır ve indir", BackColor = Color.FromArgb(25, 91, 70), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            paste.SetBounds(446, 102, 124, 34);
            paste.Click += delegate { ReadClipboard(true); };
            field.Pasted += delegate { if (Audio.VideoId(field.Text) != null) Submit(field.Text); };
            field.KeyDown += delegate(object s, KeyEventArgs e) {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(field.Text); }
            };
            monitor.Text = "Bağlantıyı kopyalayınca da indir";
            audioMode.SetBounds(24, 144, 82, 26);
            videoMode.SetBounds(24, 171, 144, 26);
            audioMode.Click += delegate { Preferences.Video = false; };
            videoMode.Click += delegate { Preferences.Video = true; };
            videoMode.CheckedChanged += delegate { if (!refreshingMode) Preferences.Video = videoMode.Checked; };
            Activated += delegate { SyncMode(); };
            SyncMode();
            monitor.SetBounds(230, 144, 340, 26);
            monitor.Checked = Object.Equals(Registry.GetValue(Prefs, "Clipboard", 0), 1);
            monitor.CheckedChanged += delegate {
                Registry.SetValue(Prefs, "Clipboard", monitor.Checked ? 1 : 0, RegistryValueKind.DWord);
                UpdateListener();
            };
            history.SetBounds(24, 206, 546, 105);
            history.IntegralHeight = false;
            history.HorizontalScrollbar = true;
            history.SelectedIndexChanged += delegate { reveal.Enabled = history.SelectedItem != null; };
            history.DoubleClick += delegate { Reveal(); };
            reveal.Text = "Dosyayı göster";
            reveal.Enabled = false;
            reveal.SetBounds(24, 322, 132, 34);
            reveal.Click += delegate { Reveal(); };
            var folder = new Button { Text = "İndirilenler’i aç" };
            folder.SetBounds(165, 322, 127, 34);
            folder.Click += delegate { Process.Start("explorer.exe", "\"" + Audio.Downloads() + "\""); };
            var settings = new Button { Text = "Ayarlar" };
            settings.SetBounds(301, 322, 86, 34);
            var settingsMenu = new ContextMenuStrip();
            var logoItem = (ToolStripMenuItem)settingsMenu.Items.Add("YouTube’da indirme logosunu göster");
            logoItem.Click += delegate {
                bool enabled = !Preferences.Get("YouTubeLogo", true);
                Preferences.Set("YouTubeLogo", enabled);
                overlay.Watch(enabled);
            };
            var startupItem = settingsMenu.Items.Add("Windows ile başlat") as ToolStripMenuItem;
            startupItem.Click += delegate { Preferences.Startup = !Preferences.Startup; };
            var trayItem = settingsMenu.Items.Add("Sistem tepsisine küçült") as ToolStripMenuItem;
            trayItem.Click += delegate { Preferences.Set("Tray", !Preferences.Get("Tray", true)); };
            var autoItem = settingsMenu.Items.Add("Güncellemeleri otomatik kontrol et") as ToolStripMenuItem;
            autoItem.Click += delegate {
                bool enabled = !Preferences.Get("AutoUpdate", true);
                Preferences.Set("AutoUpdate", enabled);
                if (enabled) CheckUpdate(false);
            };
            settings.Click += delegate {
                logoItem.Checked = Preferences.Get("YouTubeLogo", true);
                startupItem.Checked = Preferences.Startup;
                trayItem.Checked = Preferences.Get("Tray", true);
                autoItem.Checked = Preferences.Get("AutoUpdate", true);
                settingsMenu.Show(settings, 0, settings.Height);
            };
            update.SetBounds(395, 322, 175, 34);
            update.Click += delegate { CheckUpdate(true); };
            var version = new Label { Text = "Sürüm " + Updates.VersionName, ForeColor = Color.DimGray, Left = 24, Top = 369, AutoSize = true };
            Controls.AddRange(new Control[] { title, status, field, paste, audioMode, videoMode, monitor, history, reveal, folder, settings, update, version });
            var menu = new ContextMenuStrip();
            menu.Items.Add("Pencereyi aç", null, delegate { Restore(); });
            menu.Items.Add("Çıkış", null, delegate {
                if (running) { Restore(); status.Text = "Çıkmak için sıradaki indirmelerin bitmesini bekle."; return; }
                exiting = true; Close();
            });
            tray = new NotifyIcon { Icon = Icon, Text = Text, Visible = true, ContextMenuStrip = menu };
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Restore(); };
            if (startup && Preferences.Get("Tray", true)) { WindowState = FormWindowState.Minimized; ShowInTaskbar = false; }
            Resize += delegate { if (WindowState == FormWindowState.Minimized && Preferences.Get("Tray", true)) Hide(); };
            Shown += delegate {
                overlay.Watch(Preferences.Get("YouTubeLogo", true));
                UpdateListener(); field.Focus();
                if (startup && Preferences.Get("Tray", true)) Hide();
                updateTimer.Tick += delegate { if (Preferences.Get("AutoUpdate", true)) CheckUpdate(false); };
                updateTimer.Start();
                if (Preferences.Get("AutoUpdate", true)) CheckUpdate(false);
            };
            FormClosing += delegate(object s, FormClosingEventArgs e) {
                if (e.CloseReason == CloseReason.UserClosing && !exiting) {
                    if (Preferences.Get("Tray", true)) { e.Cancel = true; Hide(); }
                    else if (running) { e.Cancel = true; status.Text = "İndirmeler tamamlandığında kapatabilirsin."; }
                }
            };
            FormClosed += delegate { overlay.Dispose(); notice.Dispose(); if (listening) RemoveClipboardFormatListener(Handle); updateTimer.Dispose(); tray.Dispose(); menu.Dispose(); settingsMenu.Dispose(); };
        }

        void SyncMode()
        {
            refreshingMode = true;
            videoMode.Checked = Preferences.Video;
            audioMode.Checked = !videoMode.Checked;
            refreshingMode = false;
        }
        async void CheckUpdate(bool install)
        {
            if (updating || (install && running)) {
                if (install && running) status.Text = "Güncelleme için indirmelerin bitmesini bekle.";
                return;
            }
            updating = true;
            update.Enabled = false;
            try {
                var next = await Updates.Check();
                if (IsDisposed) return;
                if (next == null) { if (install) status.Text = "Güncel sürümü kullanıyorsun · " + Updates.VersionName; return; }
                update.Text = "Güncelle · " + next.Version;
                if (!install) return;
                status.Text = "Güncelleme indiriliyor…";
                Enabled = false;
                var installer = await next.GetInstaller();
                if (running || IsDisposed) return;
                Process.Start(installer, "/update " + Process.GetCurrentProcess().Id);
                exiting = true;
                Close();
            }
            catch (Exception e) { if (install && !IsDisposed) status.Text = "Güncelleme tamamlanamadı. " + e.Message; }
            finally { updating = false; if (!IsDisposed) { Enabled = true; update.Enabled = true; } }
        }

        void UpdateListener()
        {
            if (monitor.Checked && !listening) listening = AddClipboardFormatListener(Handle);
            else if (!monitor.Checked && listening) { RemoveClipboardFormatListener(Handle); listening = false; }
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x31D && listening) BeginInvoke(new Action(delegate { ReadClipboard(false); }));
        }
        public void Restore() { ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate(); }
        void ReadClipboard(bool explicitPaste)
        {
            try {
                var url = Clipboard.GetText();
                if (explicitPaste || Audio.VideoId(url) != null) Submit(url);
            } catch (ExternalException) { if (explicitPaste) status.Text = "Pano meşgul. Tekrar yapıştır."; }
        }
        sealed class Entry
        {
            public string FilePath, Detail;
            public override string ToString() { return FilePath == null ? Detail : Path.GetFileName(FilePath); }
        }
        void Reveal()
        {
            var entry = history.SelectedItem as Entry;
            if (entry == null) return;
            if (entry.FilePath == null) { MessageBox.Show(this, entry.Detail, Text); return; }
            if (File.Exists(entry.FilePath)) Process.Start("explorer.exe", "/select,\"" + entry.FilePath + "\"");
            else status.Text = "Dosya taşınmış veya silinmiş.";
        }
        async void Submit(string url)
        {
            var id = Audio.VideoId(url);
            if (id == null) { status.Text = "Geçerli bir YouTube video bağlantısı yapıştır."; return; }
            field.Clear();
            SyncMode();
            var job = new Job { Id = id, Video = videoMode.Checked };
            if (!pending.Add(job.Key)) return;
            queue.Enqueue(job);
            if (running) { status.Text = "İndirme sürüyor · Sırada " + queue.Count; return; }
            running = true;
            try
            {
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    status.Text = (current.Video ? "Video indiriliyor…  " : "Ses indiriliyor…  ") + current.Id;
                    var clock = Stopwatch.StartNew();
                    notice.Started(current.Video, current.Id, clock);
                    var entry = new Entry();
                    try {
                        entry.FilePath = await Task.Run(() => Audio.Download("https://youtu.be/" + current.Id, current.Video));
                        status.Text = "Dosya hazır · " + clock.Elapsed.TotalSeconds.ToString("0.0") + " sn";
                        notice.Finished(true, Path.GetFileName(entry.FilePath));
                    } catch (Exception e) {
                        entry.Detail = current.Id + " · " + e.Message;
                        status.Text = "İndirme tamamlanamadı. Ayrıntı için satıra çift tıkla.";
                        notice.Finished(false, "Ayrıntılar CANCKA indirme listesinde.");
                    }
                    pending.Remove(current.Key);
                    history.Items.Insert(0, entry);
                    history.SelectedIndex = 0;
                }
            }
            finally { running = false; }
        }
    }
}
