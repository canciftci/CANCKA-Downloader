using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace CanckaDownloader
{
    internal sealed class DownloadNotice : FloatingWindow
    {
        sealed class Item
        {
            public string Caption, Detail, FilePath;
            public Stopwatch Elapsed;
            public bool Hidden;
        }
        readonly Queue<Item> finished = new Queue<Item>();
        readonly Button close = new Button();
        readonly Button folder = new Button();
        public event Action<string> ShowInFolder;
        readonly Timer timer = new Timer { Interval = 200 };
        readonly Stopwatch visibleFor = new Stopwatch();
        readonly Bitmap logo;
        Item active, result, painted;
        Screen screen;
        long lastSecond = -1;
        public DownloadNotice()
        {
            Text = "CANCKA indirme bildirimi";
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            using (var image = Image.FromStream(stream)) logo = new Bitmap(image);
            BackColor = Color.FromArgb(22, 44, 40);
            Opacity = .90;
            foreach (var button in new[] { close, folder }) {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.BackColor = BackColor;
                button.ForeColor = Color.White;
                button.Cursor = Cursors.Hand;
                button.TabStop = false;
                Controls.Add(button);
            }
            close.Text = "×";
            close.AccessibleName = "Bildirimi kapat";
            close.Click += delegate { Dismiss(); };
            folder.BackColor = Color.FromArgb(43, 75, 66);
            folder.Click += delegate {
                var item = result ?? active;
                if (item != null && ShowInFolder != null) ShowInFolder(item.FilePath);
            };
            timer.Tick += delegate { Render(); };
        }

        public void Started(bool video, string id, Stopwatch elapsed)
        {
            if (active == null && result == null) screen = Screen.FromHandle(ChromeAddress.GetForegroundWindow());
            active = new Item { Caption = video ? "Video indiriliyor" : "Ses indiriliyor", Detail = id, Elapsed = elapsed };
            Render();
        }
        public void Finished(bool success, string detail, string filePath)
        {
            if (active == null) return;
            active.Elapsed.Stop();
            active.Caption = success ? "İndirme tamamlandı" : "İndirme tamamlanamadı";
            active.Detail = detail;
            active.FilePath = filePath;
            active.Hidden = false;
            finished.Enqueue(active);
            active = null;
            painted = null;
            Render();
        }
        public void Dismiss()
        {
            if (result != null) result = null;
            else if (active != null) active.Hidden = true;
            Render();
        }
        void Render()
        {
            if (result != null && !Capture && !folder.Capture && !close.Capture && !Bounds.Contains(Cursor.Position) && visibleFor.Elapsed >= TimeSpan.FromSeconds(8)) result = null;
            if (result == null && finished.Count != 0) { result = finished.Dequeue(); visibleFor.Restart(); }
            var item = result ?? active;
            if (item == null || item.Hidden) {
                timer.Stop(); Hide(); painted = null; return;
            }
            // Refresh the target work area after a display change or unplugging a monitor.
            screen = Screen.FromPoint(new Point(screen.Bounds.Left + screen.Bounds.Width/2, screen.Bounds.Top + screen.Bounds.Height/2));
            var area = screen.WorkingArea;
            var scale = DeviceScale(screen);
            int margin = Math.Min((int)(12 * scale), Math.Min(area.Width, area.Height) / 12);
            int w = Math.Min(area.Width - 2 * margin, (int)(318 * scale));
            int h = Math.Min(area.Height - 2 * margin, (int)(116 * scale));
            var bounds = new Rectangle(area.Right - w - margin, area.Bottom - h - margin, w, h);
            if (Bounds != bounds) Bounds = bounds;
            int pad = (int)(12 * scale), size = (int)(28 * scale);
            close.SetBounds(w - size - pad, (int)(4 * scale), size, size);
            folder.SetBounds(pad, h - size - (int)(8 * scale), Math.Min(w - 2 * pad, (int)(152 * scale)), size);
            folder.Visible = item == active || item.FilePath != null;
            folder.Text = item.FilePath == null ? "İndirilenler’i aç" : "Klasörde göster";
            if (!Visible) Show();
            if (painted != item || lastSecond != (long)item.Elapsed.Elapsed.TotalSeconds) {
                painted = item; lastSecond = (long)item.Elapsed.Elapsed.TotalSeconds; Invalidate();
            }
            timer.Start();
        }
        float DeviceScale(Screen monitor)
        {
            // Initially place the hidden window on the target monitor before measuring it.
            if (!Visible && Screen.FromHandle(Handle).DeviceName != monitor.DeviceName) Location = monitor.WorkingArea.Location;
            using (var g = CreateGraphics()) return g.DpiX / 96f;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var item = result ?? active;
            if (item == null) return;
            float scale = Height/116f;
            string elapsed = item.Elapsed.Elapsed.ToString(item.Elapsed.Elapsed.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
            using (var title = new Font("Segoe UI", 14*scale, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var small = new Font("Segoe UI", 12*scale, FontStyle.Regular, GraphicsUnit.Pixel)) {
                var flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                int pad = (int)(14*scale);
                e.Graphics.DrawImage(logo, pad, (int)(8*scale), (int)(19*scale), (int)(19*scale));
                TextRenderer.DrawText(e.Graphics, "CANCKA", small, new Rectangle((int)(36*scale), (int)(6*scale), (int)(95*scale), (int)(23*scale)), Color.FromArgb(195, 238, 153), flags);
                TextRenderer.DrawText(e.Graphics, item.Caption + "   " + elapsed, title, new Rectangle(pad, (int)(30*scale), Width-2*pad, (int)(25*scale)), Color.White, flags);
                TextRenderer.DrawText(e.Graphics, item.Detail, small, new Rectangle(pad,(int)(55*scale),Width-2*pad,(int)(24*scale)), Color.FromArgb(216, 232, 223), flags);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); logo.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
