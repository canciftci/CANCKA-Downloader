using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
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

    sealed partial class MainWindow : BrandWindow
    {
        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
        static extern int SHParseDisplayName(string name, IntPtr bindContext, out IntPtr item, uint attrs, IntPtr outAttrs);
        [DllImport("shell32.dll")]
        static extern int SHOpenFolderAndSelectItems(IntPtr item, uint count, IntPtr children, uint flags);
        const string Prefs = @"HKEY_CURRENT_USER\Software\CANCKA\Downloader";
        readonly PasteField field = new PasteField();
        readonly CheckBox monitor = new CheckBox();
        readonly ListBox history = new ListBox();
        readonly SurfaceButton reveal = new SurfaceButton();
        readonly Label status = new Label();
        readonly NotifyIcon tray;
        readonly BrowserOverlay overlay;
        readonly DownloadNotice notice = new DownloadNotice();
        sealed class Job { public string Id; public bool Video; public int Number; public string Key { get { return Id + (Video ? "-v" : "-a"); } } }
        readonly Queue<Job> queue = new Queue<Job>();
        readonly HashSet<string> pending = new HashSet<string>();
        readonly Dictionary<int, CancellationTokenSource> cancellations = new Dictionary<int, CancellationTokenSource>();
        readonly RadioButton audioMode = new RadioButton { Text = Language.T("Ses", "Audio") };
        readonly RadioButton videoMode = new RadioButton { Text = Language.T("Video + ses", "Video + audio") };
        readonly SurfaceButton update = new SurfaceButton { Text = Language.T("Güncellemeyi denetle", "Check for updates") };
        readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer { Interval = 15 * 60 * 1000 };
        const int MaxActive = 3;
        int activeCount, sequence;
        bool running { get { return activeCount > 0 || queue.Count > 0; } }
        FormWindowState lastVisibleState = FormWindowState.Normal;
        bool exiting, listening, refreshingMode, updating, updatePromptOpen;
        Updates pendingUpdate;
        string snoozedVersion;
        DateTime snoozeUntil = DateTime.MinValue;

        public MainWindow(bool startup, bool resume = false)
        {
            overlay = new BrowserOverlay(Submit, ChromeAddress.GetForegroundWindow);
            Text = Language.Name;
            Icon = Icon.ExtractAssociatedIcon(typeof(MainWindow).Assembly.Location);
            status.Text = resume
                ? Language.T("Sürüm ", "Version ") + Updates.VersionName + Language.T(" hazır.", " is ready.")
                : Language.T("YouTube bağlantısını yapıştırınca indirme başlar.", "Paste a YouTube link to start downloading.");
            paste.Click += delegate { ReadClipboard(true); };
            field.Pasted += delegate { if (Audio.VideoId(field.Text) != null) Submit(field.Text); };
            field.KeyDown += delegate(object s, KeyEventArgs e) {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(field.Text); }
            };
            monitor.Text = Language.T("Bağlantıyı kopyalayınca da indir", "Download on copy");
            audioMode.Click += delegate { Preferences.Video = false; };
            videoMode.Click += delegate { Preferences.Video = true; };
            videoMode.CheckedChanged += delegate { if (!refreshingMode) Preferences.Video = videoMode.Checked; };
            Activated += delegate { SyncMode(); };
            SyncMode();
            monitor.Checked = Object.Equals(Registry.GetValue(Prefs, "Clipboard", 0), 1);
            monitor.CheckedChanged += delegate {
                Registry.SetValue(Prefs, "Clipboard", monitor.Checked ? 1 : 0, RegistryValueKind.DWord);
                UpdateListener();
            };
            history.IntegralHeight = false;
            history.HorizontalScrollbar = true;
            history.SelectedIndexChanged += delegate {
                var entry = history.SelectedItem as Entry;
                reveal.Enabled = entry != null && entry.FilePath != null;
            };
            Entry pressedEntry = null;
            history.MouseDown += delegate(object sender, MouseEventArgs e) {
                pressedEntry = e.Button == MouseButtons.Left ? EntryAt(e.Location) : null;
            };
            history.MouseClick += delegate(object sender, MouseEventArgs e) {
                var entry = EntryAt(e.Location);
                if (e.Button == MouseButtons.Left && entry != null && entry == pressedEntry) Reveal(entry);
                pressedEntry = null;
            };
            history.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Reveal(history.SelectedItem as Entry); }
            };
            notice.ShowInFolder += ShowInFolder;
            notice.CancelRequested += CancelJob;
            reveal.Text = Language.T("Klasörde göster", "Show in folder");
            reveal.Enabled = false;
            reveal.Click += delegate { Reveal(history.SelectedItem as Entry); };
            folder.Click += delegate { ShowInFolder(null); };
            var settingsMenu = new BrandMenu();
            var logoItem = (ToolStripMenuItem)settingsMenu.Items.Add(Language.T("YouTube’da indirme logosunu göster", "Show download button on YouTube"));
            logoItem.Click += delegate {
                bool enabled = !Preferences.Get("YouTubeLogo", true);
                Preferences.Set("YouTubeLogo", enabled);
                overlay.Watch(enabled);
            };
            var startupItem = settingsMenu.Items.Add(Language.T("Windows ile başlat", "Start with Windows")) as ToolStripMenuItem;
            startupItem.Click += delegate { Preferences.Startup = !Preferences.Startup; };
            var trayItem = settingsMenu.Items.Add(Language.T("Sistem tepsisine küçült", "Minimize to system tray")) as ToolStripMenuItem;
            trayItem.Click += delegate { Preferences.Set("Tray", !Preferences.Get("Tray", true)); };
            var autoItem = settingsMenu.Items.Add(Language.T("Güncellemeleri otomatik denetle", "Check for updates automatically")) as ToolStripMenuItem;
            autoItem.Click += delegate {
                bool enabled = !Preferences.Get("AutoUpdate", true);
                Preferences.Set("AutoUpdate", enabled);
                if (enabled) CheckUpdate(false);
            };
            var language = new ToolStripMenuItem("Dil / Language");
            foreach (bool english in new[] { false, true }) {
                bool choice = english;
                var item = language.DropDownItems.Add(choice ? "English" : "Türkçe") as ToolStripMenuItem;
                item.Checked = choice == Language.English;
                item.Click += delegate {
                    Language.Save(choice);
                    foreach (ToolStripMenuItem option in language.DropDownItems) option.Checked = option == item;
                    status.Text = choice ? "English will be used the next time you open the app." :
                        "Uygulama bir sonraki açılışta Türkçe olacak.";
                };
            }
            settingsMenu.Items.Add(language);
            settings.Click += delegate {
                logoItem.Checked = Preferences.Get("YouTubeLogo", true);
                startupItem.Checked = Preferences.Startup;
                trayItem.Checked = Preferences.Get("Tray", true);
                autoItem.Checked = Preferences.Get("AutoUpdate", true);
                settingsMenu.Show(settings, 0, settings.Height);
            };
            update.Click += delegate { CheckUpdate(true); };
            BuildView();
            var menu = new BrandMenu();
            var menuMark = Icon.ToBitmap();
            var trayBrand = new ToolStripLabel("CANCKA",menuMark);
            menu.Items.Add(trayBrand);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Language.T("Pencereyi aç", "Open app"), null, delegate { Restore(); });
            menu.Items.Add(Language.T("Çıkış", "Exit"), null, delegate {
                if (running) { Restore(); status.Text = Language.T("Çıkmak için sıradaki indirmelerin bitmesini bekle.", "Wait for your downloads to finish before exiting."); return; }
                exiting = true; Close();
            });
            tray = new NotifyIcon { Icon = Icon, Text = Text, Visible = true, ContextMenuStrip = menu };
            overlay.TrayActionChanged += delegate(bool download) {
                tray.Text = download ? Language.T("CANCKA · Açık videoyu indir", "CANCKA · Download current video") : Text;
            };
            tray.MouseClick += delegate(object s, MouseEventArgs e) {
                if (e.Button == MouseButtons.Left && !overlay.TryTrayDownload()) Restore();
            };
            if (startup && Preferences.Get("Tray", true)) { WindowState = FormWindowState.Minimized; }
            Resize += delegate {
                if (WindowState != FormWindowState.Minimized) lastVisibleState = WindowState;
                else if (Preferences.Get("Tray", true)) Hide();
            };
            overlay.Watch(Preferences.Get("YouTubeLogo", true));
            Shown += delegate {
                UpdateListener(); field.Focus();
                if (startup && Preferences.Get("Tray", true)) Hide();
                updateTimer.Tick += delegate { if (Preferences.Get("AutoUpdate", true)) CheckUpdate(false); };
                updateTimer.Start();
                if (!resume && Preferences.Get("AutoUpdate", true)) CheckUpdate(false);
            };
            FormClosing += delegate(object s, FormClosingEventArgs e) {
                if (e.CloseReason == CloseReason.UserClosing && !exiting) {
                    if (Preferences.Get("Tray", true)) { e.Cancel = true; Hide(); }
                    else if (running) { e.Cancel = true; status.Text = Language.T("İndirmeler tamamlandığında kapatabilirsin.", "You can close the app when your downloads finish."); }
                }
            };
            FormClosed += delegate {
                foreach (var cts in cancellations.Values) cts.Cancel();
                overlay.Dispose(); notice.Dispose();
                if (listening) { try { RemoveClipboardFormatListener(Handle); } catch (Exception) {} listening = false; }
                updateTimer.Dispose(); tray.Dispose(); menu.Dispose(); menuMark.Dispose(); settingsMenu.Dispose();
            };
        }

        internal void ExitIfIdle()
        {
            if (!running && !updating) { exiting = true; Close(); }
        }

        void SyncMode()
        {
            refreshingMode = true;
            videoMode.Checked = Preferences.Video;
            audioMode.Checked = !videoMode.Checked;
            refreshingMode = false;
        }

        void Ui(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(action); }
            catch (InvalidOperationException) { }
            catch (ObjectDisposedException) { }
        }

        async void CheckUpdate(bool install)
        {
            if (updating) {
                if (install && running)
                    SetStatus(Language.T("Güncelleme için indirmelerin bitmesini bekle.", "Wait for your downloads to finish before updating."));
                return;
            }
            updating = true;
            update.Enabled = false;
            string installer = null;
            try {
                var next = await Updates.Check();
                if (IsDisposed) return;
                if (next == null) {
                    if (install) SetStatus(Language.T("Güncel sürümü kullanıyorsun · ", "You have the latest version · ") + Updates.VersionName);
                    pendingUpdate = null;
                    return;
                }
                pendingUpdate = next;
                update.Text = Language.T("Güncelle · ", "Update · ") + next.Version;
                if (!install && !Preferences.Get("AutoUpdate", true)) return;
                if (!install) {
                    if (running) return; // keep the button ready; prompt once the queue is idle
                    if (String.Equals(snoozedVersion, next.Version, StringComparison.Ordinal) && DateTime.UtcNow < snoozeUntil)
                        return;
                    if (updatePromptOpen) return;
                    updatePromptOpen = true;
                    bool accept;
                    try { accept = BrandWindow.AskUpdate(Visible ? this : null, next.Version); }
                    finally { updatePromptOpen = false; }
                    if (!accept) {
                        snoozedVersion = next.Version;
                        snoozeUntil = DateTime.UtcNow.AddMinutes(15);
                        return;
                    }
                }
                SetStatus(Language.T("Güncelleme indiriliyor…", "Downloading update…"));
                installer = await next.GetInstaller();
                using (var locked = new FileStream(installer, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                    await Task.Run(() => next.Verify(installer));
                    if (IsDisposed || exiting) return;
                    while (running && !IsDisposed && !exiting) {
                        SetStatus(Language.T("Güncelleme, indirmelerin bitmesini bekliyor…", "Update is waiting for downloads to finish…"));
                        await Task.Delay(500);
                    }
                    if (IsDisposed || exiting || (!install && !Preferences.Get("AutoUpdate", true))) return;
                    var args = "/update " + Process.GetCurrentProcess().Id + (Visible ? "" : " /startup");
                    Process.Start(new ProcessStartInfo(installer, args) { UseShellExecute = false });
                    installer = null;
                    exiting = true;
                    Close();
                }
            }
            catch (Exception e) { if ((install || Preferences.Get("AutoUpdate", true)) && !IsDisposed) SetStatus(Language.T("Güncelleme tamamlanamadı. ", "Update failed. ") + e.Message); }
            finally {
                if (installer != null) Updates.Discard(installer);
                updating = false;
                if (!IsDisposed) update.Enabled = true;
            }
        }

        void OfferPendingUpdate()
        {
            if (pendingUpdate == null || running || updating || !Preferences.Get("AutoUpdate", true)) return;
            if (String.Equals(snoozedVersion, pendingUpdate.Version, StringComparison.Ordinal) && DateTime.UtcNow < snoozeUntil) return;
            CheckUpdate(false);
        }

        void SetStatus(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { Ui(() => { if (!IsDisposed) status.Text = text; }); return; }
            status.Text = text;
        }

        void UpdateListener()
        {
            if (!IsHandleCreated) return;
            if (monitor.Checked && !listening) listening = AddClipboardFormatListener(Handle);
            else if (!monitor.Checked && listening) { RemoveClipboardFormatListener(Handle); listening = false; }
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            listening = false;
            UpdateListener();
        }
        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (listening) {
                try { RemoveClipboardFormatListener(Handle); } catch (Exception) {}
                listening = false;
            }
            base.OnHandleDestroyed(e);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0 && viewReady) { ApplyMonitorDpi(ref m); return; }
            base.WndProc(ref m);
            if (m.Msg == 0x31D && listening) Ui(delegate { ReadClipboard(false); });
        }
        public void Restore()
        {
            // Avoid flipping ShowInTaskbar before Show when possible; Handle recreation is covered by OnHandleCreated.
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = lastVisibleState;
            if (!ShowInTaskbar) ShowInTaskbar = true;
            Activate();
        }
        void ReadClipboard(bool explicitPaste)
        {
            try {
                var url = Clipboard.GetText();
                if (explicitPaste || Audio.VideoId(url) != null) Submit(url);
            } catch (ExternalException) { if (explicitPaste) status.Text = Language.T("Pano meşgul. Tekrar yapıştır.", "Clipboard busy. Try pasting again."); }
        }
        sealed class Entry
        {
            public string FilePath, Detail;
            public override string ToString() { return FilePath == null ? Detail : Path.GetFileName(FilePath); }
        }
        Entry EntryAt(Point location)
        {
            int index = history.IndexFromPoint(location);
            return index >= 0 ? history.Items[index] as Entry : null;
        }
        void Reveal(Entry entry)
        {
            if (entry == null) return;
            if (entry.FilePath == null) { BrandWindow.ShowDetail(this, entry.Detail); return; }
            ShowInFolder(entry.FilePath);
        }
        void ShowInFolder(string filePath)
        {
            try {
                if (filePath == null) {
                    Process.Start("explorer.exe", "\"" + Audio.Downloads() + "\"");
                    return;
                }
                if (!File.Exists(filePath)) { status.Text = Language.T("Dosya taşınmış veya silinmiş.", "The file was moved or deleted."); return; }
                IntPtr item;
                Marshal.ThrowExceptionForHR(SHParseDisplayName(filePath, IntPtr.Zero, out item, 0, IntPtr.Zero));
                try { Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0)); }
                finally { Marshal.FreeCoTaskMem(item); }
            } catch (Exception ex) {
                status.Text = Language.T("Klasör gösterilemedi. ", "Could not open folder. ") + ex.Message;
            }
        }
        void Submit(string url, string title = null)
        {
            var id = Audio.VideoId(url);
            if (id == null) { status.Text = Language.T("Geçerli bir YouTube video bağlantısı yapıştır.", "Paste a valid YouTube video link."); return; }
            field.Clear();
            SyncMode();
            var job = new Job { Id = id, Video = videoMode.Checked };
            if (!pending.Add(job.Key)) return;
            job.Number = ++sequence;
            queue.Enqueue(job);
            notice.Queued(job.Number, job.Id, job.Video);
            if (!String.IsNullOrWhiteSpace(title)) notice.TitleReady(job.Number, title);
            StartWaiting();
        }

        void CancelJob(int number)
        {
            CancellationTokenSource cts;
            if (cancellations.TryGetValue(number, out cts)) {
                cts.Cancel();
                return;
            }
            var kept = new Queue<Job>();
            while (queue.Count > 0) {
                var job = queue.Dequeue();
                if (job.Number == number) {
                    pending.Remove(job.Key);
                    notice.Finished(job.Number, null, null);
                } else kept.Enqueue(job);
            }
            while (kept.Count > 0) queue.Enqueue(kept.Dequeue());
            if (!running) OfferPendingUpdate();
            else StartWaiting();
        }

        void StartWaiting()
        {
            while (activeCount < MaxActive && queue.Count > 0) {
                var job = queue.Dequeue();
                activeCount++;
                DownloadJob(job);
            }
            if (running) status.Text = Language.T("İndiriliyor · ", "Downloading · ") + activeCount + (queue.Count == 0 ? "" : Language.T("     Sırada · ", "     Queued · ") + queue.Count);
            else OfferPendingUpdate();
        }

        async void DownloadJob(Job job)
        {
            var entry = new Entry();
            var clock = Stopwatch.StartNew();
            var cts = new CancellationTokenSource();
            cancellations[job.Number] = cts;
            notice.Started(job.Number);
            try {
                entry.FilePath = await Task.Run(() => Audio.Download("https://youtu.be/" + job.Id, job.Video,
                    title => Ui(() => notice.TitleReady(job.Number, title)), cts.Token));
                SetStatus(Language.T("Dosya hazır · ", "File ready · ") + clock.Elapsed.TotalSeconds.ToString("0.0") + Language.T(" sn", " s"));
                notice.Finished(job.Number, Path.GetFileName(entry.FilePath), entry.FilePath);
            } catch (OperationCanceledException) {
                entry.Detail = job.Id + " · " + Language.T("İptal edildi", "Cancelled");
                SetStatus(Language.T("İndirme iptal edildi.", "Download cancelled."));
                notice.Finished(job.Number, null, null);
            } catch (Exception e) {
                entry.Detail = job.Id + " · " + e.Message;
                SetStatus(Language.T("İndirme tamamlanamadı. Ayrıntı için satıra tıkla.", "Download failed. Select the entry for details."));
                notice.Finished(job.Number, null, null);
            } finally {
                cancellations.Remove(job.Number);
                cts.Dispose();
                pending.Remove(job.Key);
                activeCount--;
                Ui(delegate {
                    if (IsDisposed) return;
                    emptyHistory.Visible = false;
                    history.Visible = true;
                    history.Items.Insert(0, entry);
                    history.SelectedIndex = 0;
                    StartWaiting();
                });
            }
        }
    }
}
