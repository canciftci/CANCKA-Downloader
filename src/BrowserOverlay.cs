using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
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
        readonly bool clickThrough;
        public FloatingWindow(bool clickThrough)
        {
            this.clickThrough = clickThrough;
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
                if (clickThrough) cp.ExStyle |= 0x80000 | 0x20; // layered and mouse-transparent across processes
                return cp;
            }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // MA_NOACTIVATE
            base.WndProc(ref m);
        }
        public void RoundCorners(int diameter)
        {
            int d = Math.Max(2, Math.Min(diameter, Math.Min(Height, Width)));
            using (var path = new GraphicsPath()) {
                path.AddArc(0, 0, d, d, 180, 90); path.AddArc(Width-d, 0, d, d, 270, 90);
                path.AddArc(Width-d, Height-d, d, d, 0, 90); path.AddArc(0, Height-d, d, d, 90, 90);
                path.CloseFigure();
                var old = Region; Region = new Region(path); if (old != null) old.Dispose();
            }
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
            if (mark.IsEmpty || mark.Width < 20 * scale || mark.Left > page.Left + 145 * scale ||
                mark.Top < page.Top - 2 * scale || mark.Bottom > page.Top + 86 * scale) return Rectangle.Empty;

            // Walk only the logo's ancestors to find its navigation row on YouTube and YouTube Music.
            var row = TreeWalker.ControlViewWalker.GetParent(logo);
            while (row != null) {
                var rect = row.Current.BoundingRectangle;
                if (!rect.IsEmpty && rect.Width >= page.Width * .85 && rect.Height <= 100 * scale) break;
                if (row.Current.ControlType == ControlType.Document) return Rectangle.Empty;
                row = TreeWalker.ControlViewWalker.GetParent(row);
            }
            if (row == null) return Rectangle.Empty;
            int gap = (int)Math.Ceiling(8 * scale);
            int left = (int)Math.Ceiling(mark.Right) + gap;
            int right = (int)Math.Floor(Math.Min(page.Right, row.Current.BoundingRectangle.Right)) - gap;
            double middle = mark.Top + mark.Height / 2;
            int height = (int)Math.Round(30 * scale);
            int top = (int)Math.Round(middle - height / 2.0);
            // Layout groups also cover blank header space. Reserve the hit areas of actual controls.
            var cache = new CacheRequest();
            cache.Add(AutomationElement.BoundingRectangleProperty);
            cache.Add(AutomationElement.ControlTypeProperty);
            using (cache.Activate()) {
                foreach (AutomationElement item in row.FindAll(TreeScope.Descendants, HeaderControls)) {
                    var box = item.Cached.BoundingRectangle;
                    if (box.IsEmpty || box.Width <= 0 || box.Top >= top + height || box.Bottom <= top ||
                        box.Right <= mark.Right + 1) continue;
                    var type = item.Cached.ControlType;
                    int inset = type == ControlType.ComboBox || type == ControlType.Edit ? (int)Math.Ceiling(44 * scale) : 0;
                    right = Math.Min(right, (int)Math.Floor(box.Left) - inset - gap);
                }
            }
            int width = (int)Math.Round(128 * scale);
            if (right - left < width) width = (int)Math.Round(72 * scale);
            if (right - left < width) width = height;
            return right - left >= width ? new Rectangle(left, top, width, height) : Rectangle.Empty;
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
        string requested;
        public BrowserOverlay(Action<string> download, Func<IntPtr> foregroundWindow) : base(false)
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
            MouseClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left || tab == null || tab.Window != foreground()) return;
                requested = tab.Id;
                RefreshTab();
            };
        }
        public void Watch(bool enabled)
        {
            poll.Enabled = enabled;
            if (!enabled) { tab = null; requested = null; Hide(); }
        }
        async void RefreshTab()
        {
            IntPtr window = foreground();
            if (tab != null && tab.Window != window) { tab = null; requested = null; Hide(); }
            if (reading) return;
            reading = true;
            // Consume clicks only in a read that starts after the click.
            var click = requested; requested = null;
            try {
                var current = await Task.Run(() => reader.Read(window));
                if (IsDisposed || !poll.Enabled) return;
                if (current == null || window != foreground()) { tab = null; Hide(); return; }
                tab = current;
                var bounds = current.Button;
                if (bounds.Size != Size) { Bounds = bounds; RoundCorners(bounds.Height); }
                else if (Location != bounds.Location) Location = bounds.Location;
                if (!Visible) Show();
                // Chrome can cover a still-visible badge during fast tab/window switches.
                var under = WindowFromPoint(new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2));
                if (GetAncestor(under, 2) == window)
                    SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); // TOPMOST, no move/size/activation
                if (click == current.Id) submit("https://youtu.be/" + current.Id);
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
