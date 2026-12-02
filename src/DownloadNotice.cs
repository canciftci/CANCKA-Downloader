using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CanckaDownloader
{
    internal sealed class DownloadNotice : FloatingWindow
    {
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);

        sealed class Row : Panel
        {
            public readonly Label Title = new Label { AutoEllipsis = true, UseMnemonic = false };
            public readonly Label State = new Label();
            public readonly Button Close = new Button { Text = "×", AccessibleName = Language.T("Bildirimi kapat", "Dismiss notification") };
            public readonly Button Folder = new Button { Text = Language.T("İndirilenler’i aç", "Open Downloads") };
            public readonly Stopwatch Clock = new Stopwatch();
            public readonly Stopwatch CompletedFor = new Stopwatch();
            public string FilePath;
            public bool Dismissed;
            public bool Active;
            public string Caption = Language.T("Sırada", "Queued");
            public Row()
            {
                foreach (var b in new[] { Close, Folder }) {
                    b.FlatStyle = FlatStyle.Flat;
                    b.FlatAppearance.BorderSize = 0;
                    b.Cursor = Cursors.Hand;
                    b.TabStop = false;
                    b.UseMnemonic = false;
                }
                Folder.BackColor = Color.FromArgb(43, 75, 66);
                State.ForeColor = Color.FromArgb(195, 238, 153);
                Controls.AddRange(new Control[] { Title, State, Folder, Close });
            }
            public void Arrange(int w, float scale)
            {
                Func<int, int> px = n => (int)Math.Round(n * scale);
                Size = new Size(w, px(80));
                Title.SetBounds(px(12), px(4), w-px(54), px(24));
                Close.SetBounds(w-px(38), px(3), px(32), px(28));
                State.SetBounds(px(12), px(40), w-px(151), px(25));
                Folder.SetBounds(w-px(132), px(37), px(120), px(29));
            }
        }

        readonly SortedDictionary<int, Row> rows = new SortedDictionary<int, Row>();
        readonly Panel list = new Panel { AutoScroll = true };
        readonly Timer timer = new Timer { Interval = 250 };
        readonly Label header = new Label { Text = Language.T("CANCKA  ·  İndirmeler", "CANCKA  ·  Downloads") };
        Screen monitor;
        public event Action<string> ShowInFolder;
        public event Action<int> CancelRequested;

        public DownloadNotice()
        {
            Text = Language.Name;
            Font = new Font(Language.BodyFont, 9);
            BackColor = Color.FromArgb(22, 44, 40);
            ForeColor = Color.White;
            Opacity = .94;
            Controls.AddRange(new Control[] { header, list });
            timer.Tick += delegate {
                var expired = new List<int>();
                foreach (var pair in rows) {
                    var r = pair.Value;
                    if (r.CompletedFor.Elapsed.TotalSeconds >= 8 && !Bounds.Contains(Cursor.Position)
                        && !r.Folder.Capture && !r.Close.Capture) expired.Add(pair.Key);
                    else if (r.Clock.IsRunning) UpdateState(r);
                }
                foreach (var n in expired) Remove(n);
                if (expired.Count > 0 || (Visible && (monitor == null || !monitor.WorkingArea.Contains(Bounds)))) Arrange();
            };
        }

        public void Queued(int number, string id, bool video)
        {
            if (!Visible || monitor == null) monitor = Screen.FromHandle(ChromeAddress.GetForegroundWindow()) ?? Screen.PrimaryScreen;
            var row = new Row();
            row.Title.Text = number + ". " + (video ? "Video" : Language.T("Ses", "Audio")) + " · " + id;
            row.Folder.Text = Language.T("İptal", "Cancel");
            row.Close.Click += delegate {
                if (row.CompletedFor.IsRunning) Remove(number);
                else {
                    if (CancelRequested != null) CancelRequested(number);
                    row.Dismissed = true; row.Hide();
                }
                Arrange();
            };
            row.Folder.Click += delegate {
                if (row.Active || !row.CompletedFor.IsRunning) {
                    if (CancelRequested != null) CancelRequested(number);
                    return;
                }
                if (ShowInFolder != null) ShowInFolder(row.FilePath);
            };
            rows.Add(number, row);
            list.Controls.Add(row);
            UpdateState(row);
            Arrange();
        }
        public void Started(int number)
        {
            var r = rows[number];
            r.Active = true;
            r.Caption = Language.T("İndiriliyor", "Downloading");
            r.Folder.Text = Language.T("İptal", "Cancel");
            r.Clock.Start();
            UpdateState(r);
        }
        public void TitleReady(int number, string title)
        {
            Row r;
            if (rows.TryGetValue(number, out r) && !r.CompletedFor.IsRunning)
                r.Title.Text = number + ". " + title;
        }
        public void Finished(int number, string name, string filePath)
        {
            Row r;
            if (!rows.TryGetValue(number, out r)) return;
            r.Active = false;
            r.Clock.Stop();
            r.CompletedFor.Start();
            r.Caption = filePath == null ? Language.T("Başarısız", "Failed") : Language.T("İndirildi", "Downloaded");
            if (name != null) r.Title.Text = number + ". " + name;
            r.FilePath = filePath;
            r.Folder.Text = Language.T("Klasörde göster", "Show in folder");
            r.Folder.Visible = filePath != null;
            r.Dismissed = false;
            r.Show();
            UpdateState(r);
            Arrange();
        }
        static void UpdateState(Row r)
        {
            r.State.Text = r.Caption + (!r.Clock.IsRunning && !r.CompletedFor.IsRunning ? "" : "   " + r.Clock.Elapsed.ToString(@"m\:ss"));
        }
        void Remove(int number)
        {
            var r = rows[number];
            rows.Remove(number);
            r.Dispose();
        }
        float CurrentScale()
        {
            try {
                if (IsHandleCreated) return Math.Max(1f, GetDpiForWindow(Handle) / 96f);
            } catch (EntryPointNotFoundException) { }
            if (monitor != null) return monitor.Bounds.Width > 0 ? 1f : 1f;
            return 1f;
        }
        void Arrange()
        {
            // A parent's hidden state also makes Control.Visible false.
            // Track dismissal independently so a hidden transfer can return on completion.
            int count = 0;
            foreach (var r in rows.Values) if (!r.Dismissed) count++;
            if (count == 0) { Hide(); timer.Stop(); return; }
            if (monitor == null) monitor = Screen.PrimaryScreen;
            else monitor = Screen.FromPoint(new Point(monitor.Bounds.Left + monitor.Bounds.Width/2, monitor.Bounds.Top + monitor.Bounds.Height/2)) ?? monitor;
            var area = monitor.WorkingArea;
            if (!Visible) Location = area.Location;
            float scale = CurrentScale();
            if (IsHandleCreated) {
                try { scale = Math.Max(1f, GetDpiForWindow(Handle) / 96f); }
                catch (EntryPointNotFoundException) { }
            }
            int margin = (int)(12 * scale), heading = (int)(32 * scale);
            int w = Math.Min((int)(350 * scale), area.Width - 2 * margin);
            int rowHeight = (int)Math.Round(80 * scale);
            int h = Math.Min(heading + count * rowHeight, Math.Min(area.Height - 2 * margin, heading + Math.Min(5 * rowHeight, area.Height / 2)));
            Bounds = new Rectangle(area.Right - margin - w, area.Bottom - margin - h, w, h);
            header.SetBounds(margin, (int)(8 * scale), w - 2 * margin, heading);
            list.SetBounds(0, heading, w, h - heading);
            int usable = w - (count * rowHeight > list.Height ? SystemInformation.VerticalScrollBarWidth : 0);
            list.SuspendLayout();
            int y = list.AutoScrollPosition.Y;
            foreach (var r in rows.Values) {
                if (r.Dismissed) continue;
                r.Arrange(usable, scale);
                r.Location = new Point(0, y);
                y += rowHeight;
            }
            list.AutoScrollMinSize = new Size(0, count * rowHeight);
            list.ResumeLayout();
            if (!Visible) Show();
            timer.Start();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
