using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal class BrandWindow : Form
{
    internal static Color Pine { get { return SystemInformation.HighContrast ? SystemColors.Control : Color.FromArgb(19,56,47); } }
    internal static Color LightInk { get { return SystemInformation.HighContrast ? SystemColors.ControlText : Color.FromArgb(245,248,241); } }

    sealed class CaptionKey : Button
    {
        readonly string action;
        readonly BrandWindow host;
        bool hover;
        public CaptionKey(BrandWindow owner, string kind)
        {
            host = owner; action = kind; Name = kind;
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            AccessibleRole = AccessibleRole.PushButton;
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var fill = hover ? (SystemInformation.HighContrast ? SystemColors.Highlight :
                action == "Close" ? Color.FromArgb(139,58,55) : Color.FromArgb(45,84,72)) : Pine;
            g.Clear(fill);
            var ink = hover && SystemInformation.HighContrast ? SystemColors.HighlightText : LightInk;
            float s = Math.Max(8, Math.Min(Width,Height)*.29f);
            float x = (Width-s)/2, y = (Height-s)/2;
            using(var pen = new Pen(ink, Math.Max(1.4f,s/8f))) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (action == "Close") {
                    g.DrawLine(pen,x,y,x+s,y+s); g.DrawLine(pen,x+s,y,x,y+s);
                } else if (action == "Minimize") g.DrawLine(pen,x,y+s*.7f,x+s,y+s*.7f);
                else if (host.WindowState == FormWindowState.Maximized) {
                    g.DrawLines(pen,new[]{new PointF(x+s*.25f,y+s*.25f), new PointF(x+s*.25f,y),new PointF(x+s,y),new PointF(x+s,y+s*.75f),new PointF(x+s*.75f,y+s*.75f)});
                    g.DrawRectangle(pen,x,y+s*.25f,s*.75f,s*.75f);
                } else g.DrawRectangle(pen,x,y,s,s);
            }
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-3,-3),ink,fill);
        }
    }

    sealed class CaptionBand : Panel
    {
        readonly BrandWindow host;
        readonly Control accessory;
        readonly Bitmap mark;
        readonly CaptionKey minimize, maximize, close;
        readonly ToolTip tips = new ToolTip();
        Font wordmark, subtitle;
        public CaptionBand(BrandWindow owner, Control extra)
        {
            host = owner; accessory = extra; Name = "CanckaTitle"; DoubleBuffered = true;
            AccessibleRole = AccessibleRole.TitleBar; Dock = DockStyle.Top;
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            using (var original = Image.FromStream(source)) mark = new Bitmap(original);
            minimize = Key("Minimize",delegate { host.WindowState = FormWindowState.Minimized; });
            maximize = Key("Maximize",delegate { host.WindowState = host.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; });
            close = Key("Close",delegate { host.Close(); });
            if (extra != null) Controls.Add(extra);
        }
        CaptionKey Key(string name, EventHandler click)
        {
            var key = new CaptionKey(host,name);
            key.Click += click; Controls.Add(key); return key;
        }
        void LabelKey(CaptionKey key, string label)
        {
            if (key.AccessibleName == label) return;
            key.AccessibleName = label;
            tips.SetToolTip(key,label);
        }
        internal void RefreshTitle()
        {
            AccessibleName = host.Text;
            LabelKey(minimize, Language.T("Küçült","Minimize"));
            LabelKey(maximize,host.WindowState == FormWindowState.Maximized ?
                Language.T("Önceki boyut","Restore size") : Language.T("Büyüt","Maximize"));
            LabelKey(close,Language.T("Kapat","Close"));
            maximize.Invalidate(); Invalidate();
        }
        public void ScaleTo(int dpi)
        {
            float scale = dpi / 96f;
            if (wordmark != null) { wordmark.Dispose(); subtitle.Dispose(); }
            wordmark = new Font(Language.HeadingFont,20*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            subtitle = new Font(Language.BodyFont,14*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            Height = (int)Math.Round(54*scale);
            PerformLayout(); Invalidate();
        }
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (close == null || wordmark == null) return;
            int w = Math.Max(24,(int)(Height*.72)), h = Math.Max(22,(int)(Height*.64));
            int right = Width, y = (Height-h)/2;
            foreach (var key in new[] {close,maximize,minimize}) {
                bool enabled = key == close || (key == maximize ? host.MaximizeBox : host.MinimizeBox);
                key.Visible = enabled;
                if (enabled) { right -= w; key.SetBounds(right,y,w,h); }
            }
            if (accessory != null) {
                int aw = TextRenderer.MeasureText(accessory.Text,accessory.Font).Width + (int)(Height*.72);
                accessory.SetBounds(right-aw-Height/5,y,aw,h);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Pine);
            if (wordmark == null) return;
            int gap = Height/5, side = Height*3/5, x = gap;
            int end = accessory != null ? accessory.Left : host.MinimizeBox ? minimize.Left : host.MaximizeBox ? maximize.Left : close.Left;
            var flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            e.Graphics.DrawImage(mark,x,(Height-side)/2,side,side);
            x += side+gap;
            int nameWidth = TextRenderer.MeasureText("CANCKA",wordmark,Size.Empty,TextFormatFlags.NoPadding).Width+2;
            if (end-x < nameWidth+gap) return;
            TextRenderer.DrawText(e.Graphics,"CANCKA",wordmark,new Rectangle(x,0,nameWidth,Height),LightInk,flags);
            x += nameWidth+gap;
            string name = host.Text.StartsWith("CANCKA - ") ? host.Text.Substring(9) : host.Text;
            if (end-x > Height) TextRenderer.DrawText(e.Graphics,name,subtitle,new Rectangle(x,0,end-x-gap,Height),
                SystemInformation.HighContrast ? LightInk : Color.FromArgb(191,216,197),flags);
        }
        protected override void WndProc(ref Message m)
        {
            // Route the empty band to the form for native caption dragging and double-click.
            if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; }
            base.WndProc(ref m);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { tips.Dispose(); mark.Dispose(); if (wordmark != null) { wordmark.Dispose(); subtitle.Dispose(); } }
            base.Dispose(disposing);
        }
    }

    public BrandWindow() { FormBorderStyle = FormBorderStyle.None; }
    protected override CreateParams CreateParams
    {
        get {
            var cp = base.CreateParams;
            cp.Style |= 0x00040000 | 0x00080000; // WS_THICKFRAME | WS_SYSMENU
            if (MinimizeBox) cp.Style |= 0x00020000;
            if (MaximizeBox) cp.Style |= 0x00010000;
            return cp;
        }
    }
    CaptionBand band;
    int frameDpi;
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [StructLayout(LayoutKind.Sequential)]
    struct TrackLimits { public Point Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }
    [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
    internal void AddCaption(Control accessory)
    {
        band = new CaptionBand(this,accessory);
        Controls.Add(band);
        // Docking processes controls back to front. Reserve the caption before the fill panel.
        band.SendToBack();
        RefreshFrame();
        band.RefreshTitle();
    }
    protected void RefreshFrame()
    {
        if (band == null || IsDisposed) return;
        int dpi;
        try { dpi=(int)GetDpiForWindow(Handle); } catch (EntryPointNotFoundException) { using (var g=CreateGraphics()) dpi=(int)g.DpiX; }
        dpi=Math.Max(dpi,96);
        if (frameDpi!=dpi) { frameDpi=dpi; band.ScaleTo(dpi); }
        var pad = new Padding(WindowState==FormWindowState.Maximized ? 0 : (int)Math.Ceiling(4*dpi/96.0));
        if (Padding != pad) Padding=pad;
        band.RefreshTitle();
    }
    internal static void ShowDetail(Form owner, string message)
    {
        using (var dialog = new BrandWindow { Text = Language.Name, MaximizeBox = false, MinimizeBox = false,
            ShowInTaskbar = owner == null, StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
            BackColor = Color.FromArgb(242,245,241), Font = new Font(Language.BodyFont,10) }) {
            var area = owner == null ? Screen.FromPoint(Cursor.Position).WorkingArea : Screen.FromControl(owner).WorkingArea;
            using(var g = dialog.CreateGraphics()) {
                dialog.Size = new Size(Math.Min(area.Width,(int)(460*g.DpiX/96)),Math.Min(area.Height,(int)(255*g.DpiY/96)));
            }
            var detail = new TextBox { ReadOnly = true, Multiline = true, Dock = DockStyle.Fill,
                ScrollBars = ScrollBars.Vertical, Text = message, BackColor = dialog.BackColor, BorderStyle = BorderStyle.None };
            var ok = new Button { Text = Language.T("Tamam","OK"), Dock = DockStyle.Bottom,
                Height = dialog.Font.Height*2, FlatStyle = FlatStyle.Flat, ForeColor = LightInk, BackColor = Pine, DialogResult = DialogResult.OK };
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            body.Controls.Add(detail); body.Controls.Add(ok);
            dialog.Controls.Add(body); dialog.AddCaption(null);
            dialog.AcceptButton = dialog.CancelButton = ok;
            dialog.ShowDialog(owner);
        }
    }
    internal static bool AskUpdate(Form owner, string version)
    {
        using (var dialog = new BrandWindow {
            Text = Language.Name, MaximizeBox = false, MinimizeBox = false,
            ShowInTaskbar = owner == null || !owner.Visible,
            StartPosition = owner == null || !owner.Visible ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
            BackColor = Color.FromArgb(242,245,241), Font = new Font(Language.BodyFont,10) }) {
            var area = owner == null || !owner.Visible ? Screen.FromPoint(Cursor.Position).WorkingArea : Screen.FromControl(owner).WorkingArea;
            using (var g = dialog.CreateGraphics()) {
                dialog.Size = new Size(Math.Min(area.Width,(int)(460*g.DpiX/96)), Math.Min(area.Height,(int)(240*g.DpiY/96)));
            }
            var message = new Label {
                Dock = DockStyle.Fill, AutoSize = false,
                Text = Language.T("Yeni güncelleme mevcut (v" + version + "). İndirilip kurulsun mu?",
                    "A new update is available (v" + version + "). Download and install it?"),
                Padding = new Padding(4)
            };
            var actions = new FlowLayoutPanel {
                Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true, WrapContents = false, Padding = new Padding(0,8,0,0)
            };
            var yes = new Button {
                Text = Language.T("Evet / Güncelle", "Yes / Update"), AutoSize = true,
                Padding = new Padding(12,4,12,4), FlatStyle = FlatStyle.Flat,
                ForeColor = LightInk, BackColor = Pine, DialogResult = DialogResult.Yes
            };
            var later = new Button {
                Text = Language.T("Hayır / Daha sonra", "No / Later"), AutoSize = true,
                Padding = new Padding(12,4,12,4), Margin = new Padding(0,0,8,0),
                FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Pine,
                DialogResult = DialogResult.No
            };
            later.FlatAppearance.BorderColor = Color.FromArgb(178,201,188);
            actions.Controls.Add(yes); actions.Controls.Add(later);
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
            body.Controls.Add(message); body.Controls.Add(actions);
            dialog.Controls.Add(body); dialog.AddCaption(null);
            dialog.AcceptButton = yes; dialog.CancelButton = later;
            return dialog.ShowDialog(owner) == DialogResult.Yes;
        }
    }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if(band!=null) band.RefreshTitle(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if(IsHandleCreated && !Disposing) RefreshFrame(); }
    void PaintRim(IntPtr dc)
    {
        if (dc == IntPtr.Zero || WindowState != FormWindowState.Normal || SystemInformation.HighContrast) return;
        var origin = PointToScreen(Point.Empty);
        int x = origin.X - Left, y = origin.Y - Top;
        if (x <= 0 && y <= 0) return;
        using (var g = Graphics.FromHdc(dc))
        using (var brush = new SolidBrush(BackColor))
        using (var pen = new Pen(Color.FromArgb(88,109,96))) {
            g.ExcludeClip(new Rectangle(x,y,ClientSize.Width,ClientSize.Height));
            g.FillRectangle(brush,0,0,Width,Height);
            g.DrawRectangle(pen,0,0,Width-1,Height-1);
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg==0x24) { // WM_GETMINMAXINFO positions are relative to the target monitor.
            base.WndProc(ref m);
            var monitor=Screen.FromHandle(m.HWnd);
            var work=monitor.WorkingArea;
            var limits=(TrackLimits)Marshal.PtrToStructure(m.LParam,typeof(TrackLimits));
            limits.MaxPosition=new Point(work.Left-monitor.Bounds.Left,work.Top-monitor.Bounds.Top);
            limits.MaxSize=new Point(work.Width,work.Height);
            Marshal.StructureToPtr(limits,m.LParam,false);
            return;
        }
        if (m.Msg==0x83 && IsZoomed(m.HWnd)) { m.Result=IntPtr.Zero; return; }
        if (m.Msg==0x84 && band!=null) {
            long xy=m.LParam.ToInt64();
            var pt=PointToClient(new Point(unchecked((short)xy),unchecked((short)(xy>>16))));
            bool left=pt.X<Padding.Left, right=pt.X>=ClientSize.Width-Padding.Right;
            bool top=pt.Y<Padding.Top, bottom=pt.Y>=ClientSize.Height-Padding.Bottom;
            int hit=1;
            if(top) hit=left?13:right?14:12;
            else if(bottom) hit=left?16:right?17:15;
            else if(left || right) hit=left?10:11;
            else if(band.Bounds.Contains(pt)) {
                var inside=new Point(pt.X-band.Left,pt.Y-band.Top);
                if (band.GetChildAtPoint(inside,GetChildAtPointSkip.Invisible)==null) hit=2;
            }
            if (!ClientRectangle.Contains(pt)) { base.WndProc(ref m); return; }
            m.Result=new IntPtr(hit); return;
        }
        base.WndProc(ref m);
        if (m.Msg == 0x85 || m.Msg == 0x86) { // Non-client paint and active state.
            if (!IsHandleCreated || !Visible) return;
            var dc = GetWindowDC(m.HWnd);
            try { PaintRim(dc); }
            finally { if (dc != IntPtr.Zero) ReleaseDC(m.HWnd,dc); }
        } else if (m.Msg == 0x317 && (m.LParam.ToInt64() & 2) != 0) PaintRim(m.WParam); // WM_PRINT, PRF_NONCLIENT
        if(m.Msg==0x02E0) RefreshFrame();
    }
}
