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
        public Rectangle Address;
        public IntPtr Window;
        public int Dpi;
    }

    internal sealed class ChromeAddress
    {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder text, int size);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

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

                // Chrome can replace the active toolbar while keeping the same top-level HWND.
                var root = AutomationElement.FromHandle(window);
                var toolbar = root.FindFirst(TreeScope.Descendants, new AndCondition(
                    new PropertyCondition(AutomationElement.ClassNameProperty, "ToolbarView"),
                    new PropertyCondition(AutomationElement.ProcessIdProperty, pid),
                    new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
                if (toolbar == null) return null;
                var address = toolbar.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ClassNameProperty, "OmniboxViewViews"));
                if (address == null) return null;
                if (address.Current.HasKeyboardFocus || address.Current.IsOffscreen) return null;
                var box = address.Current.BoundingRectangle;
                if (box.IsEmpty || box.Width < 150 || box.Height < 16) return null;
                var value = ((ValuePattern)address.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
                if (String.IsNullOrEmpty(value)) return null;
                var id = Audio.VideoId(value.IndexOf("://", StringComparison.Ordinal) < 0 ? "https://" + value : value);
                if (id == null) return null;
                return new VideoTab { Id = id, Window = window, Dpi = (int)GetDpiForWindow(window),
                    Address = Rectangle.FromLTRB((int)box.Left, (int)box.Top, (int)box.Right, (int)box.Bottom) };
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
                var box = current.Address;
                int h = Math.Min(box.Height, Math.Max(20, 26 * current.Dpi / 96));
                int w = Math.Min(box.Width - 12, Math.Max(96, 124 * current.Dpi / 96));
                var bounds = new Rectangle(box.Right - w - 3, box.Top + (box.Height-h)/2, w, h);
                if (bounds.Size != Size) { Bounds = bounds; RoundCorners(h); }
                else if (Location != bounds.Location) Location = bounds.Location;
                if (!Visible) Show();
                // Chrome can cover a still-visible badge during fast tab/window switches.
                var under = WindowFromPoint(new Point(bounds.Left + w / 2, bounds.Top + h / 2));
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
            using (var f = new Font("Segoe UI", Height * .45f, FontStyle.Bold, GraphicsUnit.Pixel))
                TextRenderer.DrawText(e.Graphics, "CANCKA İndir", f, new Rectangle(d+3, 0, Width-d-6, Height), ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { poll.Stop(); poll.Dispose(); logo.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
