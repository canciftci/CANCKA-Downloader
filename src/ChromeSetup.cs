using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CanckaDownloader
{
    internal sealed class ChromeSetup : Form
    {
        const string InstalledEvent = @"Local\CANCKADownloader-ChromeInstalled";
        readonly Label instructions = new Label();
        readonly Label tile = new Label();
        readonly Button copy = new Button();
        readonly EventWaitHandle installed = new EventWaitHandle(false, EventResetMode.AutoReset, InstalledEvent);
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 350 };
        readonly string folder;
        Point dragStart;

        static string FindChrome()
        {
            const string key = @"Software\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe";
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            using (var k = hive.OpenSubKey(key))
            {
                var path = k == null ? null : k.GetValue("") as string;
                if (path != null && File.Exists(path.Trim('"'))) return path.Trim('"');
            }
            foreach (var root in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }) {
                var path = Path.Combine(Environment.GetFolderPath(root), @"Google\Chrome\Application\chrome.exe");
                if (File.Exists(path)) return path;
            }
            throw new FileNotFoundException("Bu bilgisayarda Google Chrome bulunamadı.");
        }

        public static void Open(Form owner, string folder)
        {
            try {
                if (!File.Exists(Path.Combine(folder, "manifest.json"))) throw new FileNotFoundException("Eklenti dosyaları bulunamadı. CANCKA kurucusunu tekrar aç.");
                var chrome = FindChrome();
                using (var guide = new ChromeSetup(folder)) {
                    var area = Screen.FromControl(owner).WorkingArea;
                    guide.Location = new Point(Math.Max(area.Left, area.Right - guide.Width - 18), Math.Max(area.Top, area.Bottom - guide.Height - 18));
                    Process.Start(new ProcessStartInfo(chrome, "chrome://extensions/") { UseShellExecute = false });
                    guide.ShowDialog(owner);
                }
            } catch (Exception e) { MessageBox.Show(owner, e.Message, "Chrome’a ekle"); }
        }

        public static void NotifyInstalled()
        {
            EventWaitHandle signal;
            if (EventWaitHandle.TryOpenExisting(InstalledEvent, out signal))
                using (signal) signal.Set();
        }

        ChromeSetup(string path)
        {
            folder = path;
            Text = "Chrome’a ekle";
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ClientSize = new Size(378, 246);
            BackColor = Color.FromArgb(247, 249, 246);
            var heading = new Label { Text = "Chrome’a ekle", Font = new Font(Font.FontFamily, 17, FontStyle.Bold), AutoSize = true, Left = 16, Top = 12 };
            instructions.SetBounds(18, 55, 342, 74);
            instructions.Text = "1. Chrome’da sağ üstten Geliştirici modu’nu aç.\n\n2. Aşağıdaki simgeyi tutup Uzantılar sayfasının boş alanına bırak.";
            tile.SetBounds(18, 139, 342, 50);
            tile.BackColor = Color.FromArgb(25, 91, 70);
            tile.ForeColor = Color.White;
            tile.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
            tile.TextAlign = ContentAlignment.MiddleCenter;
            tile.Text = "CANCKA’yı Chrome’a sürükle";
            tile.ImageAlign = ContentAlignment.MiddleLeft;
            tile.Padding = new Padding(8, 0, 0, 0);
            using (var image = Image.FromFile(Path.Combine(folder, "48.png"))) tile.Image = new Bitmap(image, 34, 34);
            tile.Cursor = Cursors.Hand;
            tile.MouseDown += delegate(object s, MouseEventArgs e) { dragStart = e.Location; };
            tile.MouseMove += delegate(object s, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left || !tile.Enabled) return;
                var threshold = SystemInformation.DragSize;
                if (Math.Abs(e.X - dragStart.X) < threshold.Width / 2 && Math.Abs(e.Y - dragStart.Y) < threshold.Height / 2) return;
                var files = new StringCollection { folder };
                var drop = new DataObject();
                drop.SetFileDropList(files);
                tile.DoDragDrop(drop, DragDropEffects.Copy);
            };
            copy.SetBounds(18, 202, 220, 32);
            copy.Text = "Klasör adresini kopyala";
            copy.Click += delegate {
                try { Clipboard.SetText(folder); instructions.Text = "Chrome’da Geliştirici modu’nu aç ve Paketlenmemiş öğe yükle’ye bas. Açılan pencerede Ctrl+V ile adresi yapıştırıp klasörü seç."; }
                catch (System.Runtime.InteropServices.ExternalException) { instructions.Text = "Pano meşgul. Klasör adresini yeniden kopyalayabilirsin."; }
            };
            var close = new Button { Text = "Kapat", DialogResult = DialogResult.Cancel };
            close.SetBounds(268, 202, 92, 32);
            CancelButton = close;
            Controls.AddRange(new Control[] { heading, instructions, tile, copy, close });
            timer.Tick += delegate {
                if (!installed.WaitOne(0)) return;
                timer.Stop();
                heading.Text = "Chrome’a eklendi";
                instructions.Text = "Chrome’da yapboz simgesini aç. CANCKA-Downloader’ın yanındaki raptiyeye bas. YouTube’da C simgesine tıklayarak indirebilirsin.";
                tile.Text = "Eklenti hazır";
                tile.Enabled = false;
                copy.Visible = false;
            };
            timer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); installed.Dispose(); if (tile.Image != null) tile.Image.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
