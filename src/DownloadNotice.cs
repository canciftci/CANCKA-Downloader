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
            public string Caption, Detail;
            public Stopwatch Elapsed;
            public bool Hidden;
        }
        readonly Queue<Item> finished = new Queue<Item>();
        readonly FloatingWindow close = new FloatingWindow(false);
        readonly Timer timer = new Timer { Interval = 200 };
        readonly Stopwatch visibleFor = new Stopwatch();
        readonly Bitmap logo;
        Item active, result, painted;
        Screen screen;
        long lastSecond = -1;
        public DownloadNotice() : base(true)
        {
            Text = "CANCKA indirme bildirimi";
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            using (var image = Image.FromStream(stream)) logo = new Bitmap(image);
            BackColor = Color.FromArgb(22, 44, 40);
            Opacity = .88;
            close.Opacity = .94;
            close.BackColor = BackColor;
            close.Text = close.AccessibleName = "Bildirimi kapat";
            close.Cursor = Cursors.Hand;
            close.Paint += delegate(object sender, PaintEventArgs e) {
                using (var pen = new Pen(Color.White, 2)) {
                    int p = close.Width/3, q = close.Width-p-1;
                    e.Graphics.DrawLine(pen, p,p,q,q); e.Graphics.DrawLine(pen, q,p,p,q);
                }
            };
            close.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Dismiss(); };
            timer.Tick += delegate { Render(); };
        }

        public void Started(bool video, string id, Stopwatch elapsed)
        {
            if (active == null && result == null) screen = Screen.FromHandle(ChromeAddress.GetForegroundWindow());
            active = new Item { Caption = video ? "Video indiriliyor" : "Ses indiriliyor", Detail = id, Elapsed = elapsed };
            Render();
        }
        public void Finished(bool success, string detail)
        {
            if (active == null) return;
            active.Elapsed.Stop();
            active.Caption = success ? "İndirme tamamlandı" : "İndirme tamamlanamadı";
            active.Detail = detail;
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
            if (result != null && visibleFor.Elapsed >= TimeSpan.FromSeconds(8)) result = null;
            if (result == null && finished.Count != 0) { result = finished.Dequeue(); visibleFor.Restart(); }
            var item = result ?? active;
            if (item == null || item.Hidden) {
                timer.Stop(); close.Hide(); Hide(); painted = null; return;
            }
            var area = screen.WorkingArea;
            var scale = DeviceScale(screen);
            int w = Math.Min(area.Width, (int)(310*scale)), h = (int)(88*scale), xSize = (int)(26*scale);
            var bounds = new Rectangle(area.Right-w-(int)(16*scale), area.Bottom-h-(int)(16*scale), w,h);
            if (Bounds != bounds) { Bounds = bounds; RoundCorners((int)(18*scale)); }
            var dismiss = new Rectangle(Right-xSize-(int)(7*scale), Top+(int)(7*scale), xSize,xSize);
            if (close.Bounds != dismiss) { close.Bounds = dismiss; close.RoundCorners(xSize); }
            if (!Visible) Show();
            if (!close.Visible) close.Show(this);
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
            float scale = Height/88f;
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
            if (disposing) { timer.Dispose(); close.Dispose(); logo.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
