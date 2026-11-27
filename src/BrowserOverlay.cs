using System;
using System.Collections.Generic;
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
        public string Id, Title;
        public Rectangle Button;
        public bool Fullscreen;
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
            int limit = end;
            var occupied = new List<Rectangle>();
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
                    int before = (int)Math.Floor(box.Left) - gap - inset;
                    int after = (int)Math.Ceiling(box.Right) + gap + inset;
                    int padding = type == ControlType.Button ? (int)Math.Ceiling(header.Height * .16) : 0;
                    occupied.Add(Rectangle.FromLTRB(before - padding, top, after + padding, top + height));
                    end = Math.Min(end, before);
                }
            }
            int width = (int)Math.Round(128 * scale);
            if (end - left < width) width = (int)Math.Round(72 * scale);
            if (end - left < width) width = height;
            if (end - left >= width) return new Rectangle(left, top, width, height);

            // Search the same header from left to right, keeping the search field and other controls clear.
            int side = Math.Min(height, Math.Max(16, (int)Math.Round(24 * scale)));
            int y = top + (height - side) / 2;
            occupied.Sort(delegate(Rectangle a, Rectangle b) { return a.Left.CompareTo(b.Left); });
            foreach (var block in occupied) {
                if (left + side <= Math.Min(block.Left, limit)) return new Rectangle(left, y, side, side);
                left = Math.Max(left, block.Right);
            }
            return left + side <= limit ? new Rectangle(left, y, side, side) : Rectangle.Empty;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WinRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out WinRect bounds);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam,
            IntPtr lParam, uint flags, uint timeout, out IntPtr result);

        static bool CaptionPoint(IntPtr window, int x, int y)
        {
            if (x < short.MinValue || x > short.MaxValue || y < short.MinValue || y > short.MaxValue) return false;
            IntPtr hit;
            var point = new IntPtr(unchecked((y << 16) | (x & 0xffff)));
            return SendMessageTimeout(window, 0x84, IntPtr.Zero, point, 2, 35, out hit) != IntPtr.Zero && hit.ToInt32() == 2;
        }

        static Rectangle VisibleFrame(IntPtr window)
        {
            WinRect win;
            if (!GetWindowRect(window, out win)) return Rectangle.Empty;
            return Rectangle.Intersect(Rectangle.FromLTRB(win.Left, win.Top, win.Right, win.Bottom), Screen.FromHandle(window).Bounds);
        }

        static Rectangle CaptionButton(IntPtr window, AutomationElement root, Rectangle frame, System.Windows.Rect page, int dpi)
        {
            if (page.IsEmpty || frame.IsEmpty) return Rectangle.Empty;
            if (page.Top - frame.Top < 18) return Rectangle.Empty;
            var strip = root.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ClassNameProperty, "TabContainer"),
                new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
            if (strip == null) return Rectangle.Empty;
            var tabs = strip.Current.BoundingRectangle;
            if (tabs.IsEmpty || tabs.Top >= page.Top || tabs.Height <= 0) return Rectangle.Empty;
            int side = Math.Min((int)Math.Round(22 * dpi / 96.0), (int)(tabs.Height * .65));
            if (side < 16) return Rectangle.Empty;
            int top = (int)Math.Round(tabs.Top + (tabs.Height - side) / 2);
            if (top < frame.Top || top + side >= Math.Min(frame.Bottom, page.Top)) return Rectangle.Empty;
            // Only use points Chrome itself identifies as draggable non-client caption.
            // This excludes tabs, the new-tab button, caption buttons, omnibox and the entire document.
            var elapsed = Stopwatch.StartNew();
            for (int x = frame.Right - side - 4; x >= frame.Left + 4; x -= Math.Max(4, side / 3)) {
                if (elapsed.ElapsedMilliseconds > 100) break;
                int right = x + side - 1, bottom = top + side - 1;
                if (CaptionPoint(window, x + side/2, top + side/2) &&
                    CaptionPoint(window, x, top) && CaptionPoint(window, right, top) &&
                    CaptionPoint(window, x, bottom) && CaptionPoint(window, right, bottom))
                    return new Rectangle(x, top, side, side);
            }
            return Rectangle.Empty;
        }

        public static bool IsTaskbar(IntPtr window)
        {
            var name = new StringBuilder(80);
            GetClassName(window, name, name.Capacity);
            switch (name.ToString()) {
                case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd": case "NotifyIconOverflowWindow":
                case "TopLevelWindowForOverflowXamlIsland": return true;
                default: return false;
            }
        }

        // Called serially on a worker thread. Never read a web page's editable controls.
        public VideoTab Read(IntPtr window, bool includeTitle = false)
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
                string title = includeTitle ? document.Current.Name : null;
                if (!String.IsNullOrWhiteSpace(title)) {
                    foreach (var suffix in new[] { " - YouTube Music", " - YouTube" })
                        if (title.EndsWith(suffix, StringComparison.Ordinal)) title = title.Substring(0,title.Length-suffix.Length);
                }
                var dpi = (int)GetDpiForWindow(window);
                var page = document.Current.BoundingRectangle;
                var frame = VisibleFrame(window);
                var screen = Screen.FromHandle(window).Bounds;
                var uri = new Uri(url);
                bool fillsScreen = frame == screen && !page.IsEmpty && Math.Abs(page.Left - screen.Left) <= 2 &&
                    Math.Abs(page.Top - screen.Top) <= 2 && Math.Abs(page.Right - screen.Right) <= 2 &&
                    Math.Abs(page.Bottom - screen.Bottom) <= 2;
                var button = PlaceButton(document, uri.Host.Equals("music.youtube.com", StringComparison.OrdinalIgnoreCase), dpi);
                if (fillsScreen) {
                    var player = document.FindFirst(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.AutomationIdProperty, "movie_player"));
                    var box = player == null ? System.Windows.Rect.Empty : player.Current.BoundingRectangle;
                    var logo = document.FindFirst(TreeScope.Descendants, new AndCondition(
                        new PropertyCondition(AutomationElement.AutomationIdProperty, "logo"),
                        new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
                    bool playerFills = !box.IsEmpty && box.Contains(page.Left + 2, page.Top + 2) &&
                        box.Contains(page.Right - 2, page.Bottom - 2);
                    if (playerFills || uri.AbsolutePath.StartsWith("/embed/") || (button.IsEmpty && logo == null)) {
                        int side = Math.Min(Math.Min(frame.Width, frame.Height) / 5, (int)Math.Round(34 * dpi / 96.0));
                        if (side >= 12) {
                            // Leave the seek bar, transport buttons and top title strip accessible.
                            button = new Rectangle(frame.Left + side / 2,
                                frame.Bottom - Math.Min(frame.Height / 2, side * 4), side, side);
                            return new VideoTab { Id = id, Title = title, Window = window, Button = button, Fullscreen = true };
                        }
                    }
                }
                if (button.IsEmpty || !frame.Contains(button)) button = CaptionButton(window, root, frame, page, dpi);
                return new VideoTab { Id = id, Title = title, Window = window, Button = button };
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
        readonly Action<string,string> submit;
        readonly Func<IntPtr> foreground;
        readonly Bitmap logo;
        readonly ToolTip hint = new ToolTip();
        VideoTab tab;
        bool reading;
        long clickGeneration;
        VideoTab pressed, trayTarget;
        Point pointer;
        readonly Stopwatch idle = new Stopwatch();
        readonly Func<Point> cursorPosition;
        public event Action<bool> TrayActionChanged;

        void SetTrayTarget(VideoTab target)
        {
            bool changed = (trayTarget == null) != (target == null);
            trayTarget = target;
            if (changed && TrayActionChanged != null) TrayActionChanged(target != null);
        }

        public bool TryTrayDownload()
        {
            var target = trayTarget;
            if (!poll.Enabled || target == null) return false;
            var front = foreground();
            if (front != target.Window && !ChromeAddress.IsTaskbar(front)) return false;
            VerifyTrayClick(target);
            return true;
        }

        async void VerifyTrayClick(VideoTab target)
        {
            var current = await Task.Run(() => reader.Read(target.Window,true));
            if (IsDisposed || !poll.Enabled || current == null || target.Id != current.Id || target.Window != current.Window) return;
            // A tray click stays on the same shell icon even when restoring Chrome changes its layout.
            if (trayTarget != null && (target.Id != trayTarget.Id || target.Window != trayTarget.Window)) return;
            var front = foreground();
            if (front == target.Window || ChromeAddress.IsTaskbar(front)) submit("https://youtu.be/" + target.Id,current.Title);
        }
        public BrowserOverlay(Action<string,string> download, Func<IntPtr> foregroundWindow)
            : this(download, foregroundWindow, () => Cursor.Position) { }
        internal BrowserOverlay(Action<string,string> download, Func<IntPtr> foregroundWindow, Func<Point> pointerPosition)
        {
            cursorPosition = pointerPosition;
            submit = download;
            foreground = foregroundWindow;
            using (var data = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            using (var image = Image.FromStream(data)) logo = new Bitmap(image);
            Text = AccessibleName = Language.T("CANCKA ile indir", "Download with CANCKA");
            hint.SetToolTip(this, Text);
            BackColor = Color.FromArgb(22, 87, 71);
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            poll.Tick += delegate { RefreshTab(); };
            MouseDown += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left || tab == null || foreground() != tab.Window) return;
                clickGeneration++;
                Capture = true;
                // The user can switch to the next song before the periodic poll catches up.
                var current = reader.Read(tab.Window);
                if (current != null && current.Window == foreground() && current.Button == Bounds &&
                    current.Fullscreen == tab.Fullscreen) pressed = tab = current;
            };
            MouseCaptureChanged += delegate { if (!Capture) pressed = null; };
            MouseUp += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left) return;
                var start = pressed;
                pressed = null;
                Capture = false;
                if (!ClientRectangle.Contains(e.Location) ||
                    !SameTarget(start, tab) || tab.Window != foreground()) return;
                // Confirm the displayed target before the next tab click can replace it.
                var current = reader.Read(start.Window,true);
                if (SameTarget(start, current) && foreground() == start.Window)
                    submit("https://youtu.be/" + start.Id,current.Title);
            };
        }
        static bool SameTarget(VideoTab a, VideoTab b)
        {
            return a != null && b != null && a.Id == b.Id && a.Window == b.Window && a.Button == b.Button && a.Fullscreen == b.Fullscreen;
        }

        public void Watch(bool enabled)
        {
            poll.Enabled = enabled;
            if (!enabled) { SetTrayTarget(null); tab = pressed = null; Hide(); }
        }
        async void RefreshTab()
        {
            IntPtr window = foreground();
            if (trayTarget != null && ChromeAddress.IsTaskbar(window)) return;
            if (trayTarget != null && window != trayTarget.Window) SetTrayTarget(null);
            if (tab != null && tab.Window != window) { tab = pressed = null; if (!Capture) Hide(); }
            if (reading) return;
            reading = true;
            long generation = clickGeneration;
            try {
                var current = await Task.Run(() => reader.Read(window));
                if (IsDisposed || !poll.Enabled || generation != clickGeneration) return;
                var front = foreground();
                if (window != front && trayTarget != null && ChromeAddress.IsTaskbar(front)) return;
                if (window != front) current = null;
                SetTrayTarget(current != null && current.Button.IsEmpty ? current : null);
                if (current != null && current.Button.IsEmpty) current = null;
                // Keep the original mouse target until release. Underlying links must not receive the mouse-up.
                if (Capture && !SameTarget(tab, current)) {
                    pressed = null;
                    tab = current;
                    return;
                }
                if (current == null) { tab = pressed = null; if (!Capture) Hide(); return; }
                if (Capture && Bounds != current.Button) { pressed = null; tab = current; return; }
                if (!SameTarget(tab, current)) pressed = null;
                if (current.Fullscreen) {
                    var now = cursorPosition();
                    if (!SameTarget(tab, current) || now != pointer) idle.Restart();
                    pointer = now;
                    if (idle.ElapsedMilliseconds >= 3000 && !Capture && !(Visible && current.Button.Contains(now))) {
                        tab = current;
                        Hide();
                        return;
                    }
                }
                tab = current;
                var bounds = current.Button;
                if (Bounds != bounds) Bounds = bounds;
                if (!Visible) Show();
                // Chrome can cover a still-visible badge during fast tab/window switches.
                var under = WindowFromPoint(new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2));
                if (GetAncestor(under, 2) == window)
                    SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); // TOPMOST, no move/size/activation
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
                TextRenderer.DrawText(e.Graphics, Width < Height * 3 ? Language.T("İndir", "Get") : Language.T("CANCKA İndir", "Download"), f, new Rectangle(d+3, 0, Width-d-6, Height), ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { poll.Stop(); poll.Dispose(); hint.Dispose(); logo.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
