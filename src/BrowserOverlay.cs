using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace CanckaDownloader
{
    // These windows stay out of Alt+Tab and never take the keyboard from the browser.
    internal class FloatingWindow : Form
    {

        public FloatingWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            TopMost = true;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // MA_NOACTIVATE
            base.WndProc(ref m);
        }
    }

    internal sealed class VideoTab
    {
        public string Id;
        public Rectangle Button;
        public IntPtr Window;
    }

    internal sealed class ChromeAddress
    {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder text, int size);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

        static readonly Condition VisibleDocument = new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document),
            new PropertyCondition(AutomationElement.AutomationIdProperty, "RootWebArea"),
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false));

        static readonly Condition HeaderControls = new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem));

        static Rectangle PlaceButton(AutomationElement document, bool music, int dpi)
        {
            var page = document.Current.BoundingRectangle;
            var link = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink);
            var logo = document.FindFirst(TreeScope.Descendants, music ? (Condition)new AndCondition(link,
                new PropertyCondition(AutomationElement.IsOffscreenProperty, false)) : new AndCondition(link,
                new PropertyCondition(AutomationElement.AutomationIdProperty, "logo")));
            if (logo == null || logo.Current.IsOffscreen || page.IsEmpty) return Rectangle.Empty;
            var mark = logo.Current.BoundingRectangle;
            double scale = dpi / 96.0;
            if (mark.IsEmpty || mark.Width < 1 || mark.Height < 1 || !page.IntersectsWith(mark)) return Rectangle.Empty;
            var row = TreeWalker.ControlViewWalker.GetParent(logo);
            while (row != null && row.Current.ControlType != ControlType.Document) {
                var rect = row.Current.BoundingRectangle;
                // All three rectangles come from the same rendered page and include browser zoom.
                if (!rect.IsEmpty && rect.Width >= page.Width * .85 && rect.Height <= mark.Height * 3.5 &&
                    rect.Top <= page.Top + mark.Height / 2 && rect.Bottom >= page.Top + mark.Height / 2) break;
                row = TreeWalker.ControlViewWalker.GetParent(row);
            }
            if (row == null || row.Current.ControlType == ControlType.Document) return Rectangle.Empty;
            var header = row.Current.BoundingRectangle;
            header.Intersect(page);
            if (header.IsEmpty) return Rectangle.Empty;
            int gap = Math.Max(2, (int)Math.Ceiling(Math.Min(8 * scale, header.Height / 7)));
            int height = Math.Min((int)Math.Round(30 * scale), (int)header.Height - 2 * gap);
            if (height < 16 * scale) return Rectangle.Empty;
            int top = Math.Max((int)Math.Ceiling(header.Top) + gap, Math.Min((int)(header.Bottom - gap) - height,
                (int)Math.Round(mark.Top + (mark.Height - height) / 2)));

            int left = Math.Max((int)Math.Ceiling(mark.Right), (int)Math.Ceiling(header.Left)) + gap;
            int end = (int)Math.Floor(header.Right) - gap;
            var cache = new CacheRequest();
            cache.Add(AutomationElement.BoundingRectangleProperty);
            cache.Add(AutomationElement.ControlTypeProperty);
            cache.Add(AutomationElement.IsOffscreenProperty);
            using (cache.Activate()) {
                foreach (AutomationElement item in row.FindAll(TreeScope.Descendants, HeaderControls)) {
                    var box = item.Cached.BoundingRectangle;
                    if (item.Cached.IsOffscreen || box.IsEmpty || box.Width <= 0 ||
                        box.Top >= top + height + gap || box.Bottom <= top - gap) continue;
                    var type = item.Cached.ControlType;
                    // The input's editable rectangle excludes the leading icon and the rounded border.
                    int inset = type == ControlType.ComboBox || type == ControlType.Edit ? (int)Math.Ceiling(header.Height * .8) : 0;
                    if ((int)Math.Ceiling(box.Right) + gap + inset <= left) continue;
                    end = Math.Min(end, (int)Math.Floor(box.Left) - gap - inset);
                }
            }
            int width = (int)Math.Round(128 * scale);
            if (end - left < width) width = (int)Math.Round(72 * scale);
            if (end - left < width) width = height;
            return end - left >= width ? new Rectangle(left, top, width, height) : Rectangle.Empty;
        }

        // Called serially on a worker thread. Never read a web page's editable controls.
        public VideoTab Read(IntPtr window)
        {
            if (window == IntPtr.Zero || IsIconic(window)) return null;
            try {
                var className = new StringBuilder(64);
                GetClassName(window, className, className.Capacity);
                if (className.ToString() != "Chrome_WidgetWin_1") return null;
                int pid; GetWindowThreadProcessId(window, out pid);
                using (var p = Process.GetProcessById(pid))
                    if (!p.ProcessName.Equals("chrome", StringComparison.OrdinalIgnoreCase)) return null;

                var root = AutomationElement.FromHandle(window);
                var content = root.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ClassNameProperty, "MultiContentsView"));
                if (content == null) return null;
                var document = content.FindFirst(TreeScope.Descendants, VisibleDocument);
                if (document == null) return null;
                object pattern;
                if (!document.TryGetCurrentPattern(ValuePattern.Pattern, out pattern)) return null;
                // Read the loaded document's URL even if the user is editing or has cleared the omnibox.
                var url = ((ValuePattern)pattern).Current.Value;
                var id = Audio.VideoId(url);
                if (id == null) return null;
                var dpi = (int)GetDpiForWindow(window);
                var button = PlaceButton(document, new Uri(url).Host.Equals("music.youtube.com", StringComparison.OrdinalIgnoreCase), dpi);
                if (button.IsEmpty) return null;
                return new VideoTab { Id = id, Window = window, Button = button };
            }
            catch (ElementNotAvailableException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (TimeoutException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (COMException) { return null; }
            catch (ArgumentException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }
    }

    internal sealed class BrowserOverlay : FloatingWindow
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
        readonly ChromeAddress reader = new ChromeAddress();
        readonly Timer poll = new Timer { Interval = 300 };
        readonly Action<string> submit;
        readonly Func<IntPtr> foreground;
        readonly Bitmap logo;
        readonly ToolTip hint = new ToolTip();
        VideoTab tab;
        bool reading;
        VideoTab pressed, requested;
        public BrowserOverlay(Action<string> download, Func<IntPtr> foregroundWindow)
        {
            submit = download;
            foreground = foregroundWindow;
            using (var data = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            using (var image = Image.FromStream(data)) logo = new Bitmap(image);
            Text = AccessibleName = "CANCKA ile indir";
            hint.SetToolTip(this, Text);
            BackColor = Color.FromArgb(22, 87, 71);
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            poll.Tick += delegate { RefreshTab(); };
            MouseDown += delegate(object sender, MouseEventArgs e) {
                pressed = e.Button == MouseButtons.Left ? tab : null;
                if (pressed != null) Capture = true;
            };
            MouseCaptureChanged += delegate { if (!Capture) pressed = null; };
            MouseUp += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left) return;
                var start = pressed;
                pressed = null;
                Capture = false;
                if (!ClientRectangle.Contains(e.Location) ||
                    !SameTarget(start, tab) || tab.Window != foreground()) return;
                requested = start;
                RefreshTab();
            };
        }
        static bool SameTarget(VideoTab a, VideoTab b)
        {
            return a != null && b != null && a.Id == b.Id && a.Window == b.Window && a.Button == b.Button;
        }

        public void Watch(bool enabled)
        {
            poll.Enabled = enabled;
            if (!enabled) { tab = pressed = requested = null; Hide(); }
        }
        async void RefreshTab()
        {
            IntPtr window = foreground();
            if (tab != null && tab.Window != window) { tab = pressed = requested = null; if (!Capture) Hide(); }
            if (reading) return;
            reading = true;
            // Consume clicks only in a read that starts after the click.
            var click = requested; requested = null;
            try {
                var current = await Task.Run(() => reader.Read(window));
                if (IsDisposed || !poll.Enabled) return;
                if (window != foreground()) current = null;
                // Keep the original mouse target until release. Underlying links must not receive the mouse-up.
                if (Capture && !SameTarget(tab, current)) {
                    pressed = requested = null;
                    tab = current;
                    return;
                }
                if (current == null) { tab = pressed = requested = null; if (!Capture) Hide(); return; }
                if (Capture && Bounds != current.Button) { pressed = null; tab = current; return; }
                if (!SameTarget(tab, current)) pressed = null;
                tab = current;
                var bounds = current.Button;
                if (Bounds != bounds) Bounds = bounds;
                if (!Visible) Show();
                // Chrome can cover a still-visible badge during fast tab/window switches.
                var under = WindowFromPoint(new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2));
                if (GetAncestor(under, 2) == window)
                    SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); // TOPMOST, no move/size/activation
                if (SameTarget(click, current)) submit("https://youtu.be/" + current.Id);
            }
            finally { reading = false; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int d = Height - 4;
            e.Graphics.DrawImage(logo, 3, 2, d, d);
            if (Width <= Height) return;
            using (var f = new Font("Segoe UI", Height * .45f, FontStyle.Bold, GraphicsUnit.Pixel))
                TextRenderer.DrawText(e.Graphics, Width < Height * 3 ? "İndir" : "CANCKA İndir", f, new Rectangle(d+3, 0, Width-d-6, Height), ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { poll.Stop(); poll.Dispose(); hint.Dispose(); logo.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
