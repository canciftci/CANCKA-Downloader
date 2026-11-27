using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CanckaDownloader
{
    internal static class Palette
    {
        public static readonly Color Pine = Color.FromArgb(19, 56, 47);
        public static readonly Color Moss = Color.FromArgb(29, 95, 73);
        public static readonly Color Ink = Color.FromArgb(26, 48, 41);
        public static readonly Color Muted = Color.FromArgb(78, 99, 89);
        public static readonly Color Paper = Color.FromArgb(242, 245, 241);
        public static readonly Color Line = Color.FromArgb(211, 222, 214);
        public static GraphicsPath Rounded(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var r = Rectangle.Inflate(bounds, -1, -1);
            int d = Math.Max(2, Math.Min(radius*2, Math.Min(r.Height,r.Width)));
            path.AddArc(r.Left,r.Top,d,d,180,90); path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure(); return path;
        }
    }

    internal sealed class SurfaceButton : Button
    {
        public Color Fill = Color.White, Outline = Palette.Line, Surface = Color.White;
        public string Symbol;
        bool hover;
        public SurfaceButton()
        {
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
            var g = e.Graphics;
            g.Clear(Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Palette.Rounded(ClientRectangle, Math.Max(4, Height/5)))
            using (var fill = new SolidBrush(Enabled && hover ? ControlPaint.Light(Fill, .10f) : Fill))
            using (var pen = new Pen(Focused && ShowFocusCues ? Palette.Moss : Outline, Focused && ShowFocusCues ? 2 : 1)) {
                g.FillPath(fill,path); g.DrawPath(pen,path);
            }
            var ink = Enabled ? ForeColor : Color.FromArgb(110,124,115);
            var textArea = ClientRectangle;
            if (Symbol != null) {
                int icon = (int)Math.Round(Font.Size * 1.12), gap = Math.Max(4,icon/3);
                int tw = TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                int x = Math.Max(2,(Width-tw-icon-gap)/2);
                DrawSymbol(g, Symbol, new Rectangle(x,(Height-icon)/2,icon,icon), ink);
                textArea = new Rectangle(x+icon+gap,0,tw+2,Height);
            }
            TextRenderer.DrawText(g, Text, Font, textArea, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4));
        }
        public static void DrawSymbol(Graphics g, string kind, Rectangle r, Color ink)
        {
            var state=g.Save();
            g.TranslateTransform(r.X,r.Y); g.ScaleTransform(r.Width/20f,r.Height/20f);
            using (var p=new Pen(ink,1.6f)) {
                p.StartCap=p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round;
                if (kind=="folder") g.DrawPolygon(p,new Point[]{new Point(2,5),new Point(8,5),new Point(10,7),new Point(18,7),new Point(17,16),new Point(2,16)});
                else if (kind=="settings") {
                    g.DrawLine(p,2,6,18,6); g.DrawLine(p,2,14,18,14);
                    using(var b=new SolidBrush(ink)){g.FillEllipse(b,5,3,6,6);g.FillEllipse(b,11,11,6,6);}
                } else {
                    g.DrawLine(p,10,2,10,12); g.DrawLines(p,new Point[]{new Point(6,9),new Point(10,13),new Point(14,9)});
                    g.DrawLines(p,new Point[]{new Point(3,13),new Point(3,17),new Point(17,17),new Point(17,13)});
                }
            }
            g.Restore(state);
        }
    }

    internal sealed class EmptyLibrary : Label
    {
        public EmptyLibrary() { Text=Language.T("Henüz indirme yok", "No downloads yet"); BackColor=Color.White; ForeColor=Palette.Muted; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            int d=(int)(Font.Size*1.75f), gap=Math.Max(4,d/5);
            bool stack=Height>=d+gap+Font.Height+6;
            int tw=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding).Width;
            int x=stack?(Width-d)/2:(Width-d-gap-tw)/2;
            int y=stack?(Height-d-gap-Font.Height)/2:(Height-d)/2;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var b=new SolidBrush(Color.FromArgb(231,240,232)))g.FillEllipse(b,x,y,d,d);
            SurfaceButton.DrawSymbol(g,"download",new Rectangle(x+d/5,y+d/5,d*3/5,d*3/5),Palette.Moss);
            var r=stack?new Rectangle(0,y+d+gap,Width,Font.Height+2):new Rectangle(x+d+gap,0,tw+2,Height);
            TextRenderer.DrawText(g,Text,Font,r,ForeColor,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
        }
    }

    internal sealed class WorkspaceSurface : Panel
    {
        public Rectangle Header, InputCard, LibraryCard, FieldFrame;
        public int Radius;
        public bool FieldFocused;
        public WorkspaceSurface() { DoubleBuffered = true; BackColor = Palette.Paper; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(Palette.Pine)) g.FillRectangle(brush, Header);
            foreach (var r in new[] {InputCard, LibraryCard, FieldFrame}) {
                if (r.Width < 4 || r.Height < 4) continue;
                using (var p = Palette.Rounded(r, r == FieldFrame ? Radius/2 : Radius))
                using (var border = new Pen(r == FieldFrame && FieldFocused ? Palette.Moss : Palette.Line,
                        r == FieldFrame && FieldFocused ? 2 : 1)) {
                    g.FillPath(Brushes.White,p); g.DrawPath(border,p);
                }
            }
        }
    }

    sealed partial class MainWindow
    {
        readonly Panel viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Palette.Paper };
        readonly WorkspaceSurface surface = new WorkspaceSurface();
        readonly PictureBox brandMark = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Palette.Pine };
        readonly Label brand = Caption("CANCKA", Palette.Pine, Color.White);
        readonly Label product = Caption(Language.Product, Palette.Pine, Color.FromArgb(191,216,197));
        readonly Label inputTitle = Caption(Language.T("Yeni indirme", "New download"), Color.White, Palette.Ink);
        readonly Label libraryTitle = Caption(Language.T("İndirmeler", "Downloads"), Color.White, Palette.Ink);
        readonly EmptyLibrary emptyHistory = new EmptyLibrary();
        readonly Label version = Caption(Language.T("Sürüm ", "Version ") + Updates.VersionName + "   ·   " + Language.Signature, Palette.Paper, Palette.Muted);
        readonly SurfaceButton paste = new SurfaceButton { Text = Language.T("Yapıştır ve indir", "Paste and download"), Symbol="download", Fill = Palette.Moss, Outline = Palette.Moss, ForeColor = Color.White };
        readonly SurfaceButton folder = new SurfaceButton { Text = Language.T("Klasörü aç", "Open folder"), Symbol="folder" };
        readonly SurfaceButton settings = new SurfaceButton { Text = Language.T("Ayarlar", "Settings"), Symbol="settings", Fill = Palette.Pine, Surface = Palette.Pine, Outline = Color.FromArgb(108,140,120), ForeColor = Color.White };
        readonly List<Font> viewFonts = new List<Font>();
        int viewDpi;
        bool placing, viewReady;

        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, string l);

        static Label Caption(string text, Color back, Color fore)
        {
            return new Label { Text = text, BackColor = back, ForeColor = fore,
                TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        }
        void BuildView()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable; MaximizeBox = true;
            StartPosition = FormStartPosition.Manual;
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            using (var original = Image.FromStream(resource)) brandMark.Image = new Bitmap(original);
            field.BorderStyle = BorderStyle.None; field.BackColor = Color.White; field.ForeColor = Palette.Ink;
            field.AccessibleName = Language.T("YouTube bağlantısı", "YouTube link");
            field.HandleCreated += delegate { SendMessage(field.Handle, 0x1501, new IntPtr(1), Language.T("YouTube bağlantısını yapıştır", "Paste a YouTube link")); };
            field.Enter += delegate { surface.FieldFocused = true; surface.Invalidate(surface.FieldFrame); };
            field.Leave += delegate { surface.FieldFocused = false; surface.Invalidate(surface.FieldFrame); };
            status.BackColor = Color.White; status.ForeColor = Palette.Muted; status.UseMnemonic = false;
            history.BorderStyle = BorderStyle.None; history.ForeColor = Palette.Ink; history.BackColor = Color.White;
            history.AccessibleName = Language.T("İndirilen dosyalar", "Downloaded files");
            history.Visible = false;
            emptyHistory.TextAlign = ContentAlignment.MiddleCenter;
            monitor.BackColor = Color.White; monitor.ForeColor = Palette.Muted;
            foreach (var option in new[]{audioMode,videoMode}) {
                option.Appearance = Appearance.Button; option.FlatStyle = FlatStyle.Flat;
                option.AutoSize = false; option.TextAlign = ContentAlignment.MiddleCenter; option.Cursor = Cursors.Hand;
                option.UseVisualStyleBackColor = false;
                option.FlatAppearance.BorderColor = Palette.Line; option.FlatAppearance.CheckedBackColor = Color.FromArgb(217,238,222);
                option.BackColor = Color.White; option.ForeColor = Palette.Pine;
            }
            folder.ForeColor = reveal.ForeColor = update.ForeColor = Palette.Ink;
            update.Surface = Palette.Paper; update.Fill = Palette.Paper;
            surface.Controls.AddRange(new Control[]{ brandMark,brand,product,settings,inputTitle,status,field,paste,
                audioMode,videoMode,monitor,libraryTitle,folder,reveal,history,emptyHistory,version,update });
            emptyHistory.BringToFront();
            viewport.Controls.Add(surface); Controls.Add(viewport);
            field.TabIndex=0; paste.TabIndex=1; audioMode.TabIndex=2; videoMode.TabIndex=3; monitor.TabIndex=4;
            history.TabIndex=5; reveal.TabIndex=6; folder.TabIndex=7; settings.TabIndex=8; update.TabIndex=9;
            field.TabStop = true;
            int dpi;
            try { dpi = (int)GetDpiForWindow(Handle); } catch (EntryPointNotFoundException) { using (var g=CreateGraphics()) dpi=(int)g.DpiX; }
            SetViewDpi(Math.Max(96,dpi));
            var area = Screen.FromHandle(Handle).WorkingArea;
            Size size = SizeFromClientSize(new Size(D(730),D(510)));
            size = new Size(Math.Min(size.Width,area.Width),Math.Min(size.Height,area.Height));
            Bounds = new Rectangle(area.Left+(area.Width-size.Width)/2,area.Top+(area.Height-size.Height)/2,size.Width,size.Height);
            viewReady = true;
            viewport.SizeChanged += delegate { ArrangeView(); };
            status.TextChanged += delegate { ArrangeView(); };
            update.TextChanged += delegate { ArrangeView(); };
            ArrangeView();
        }

        int D(int value) { return (int)Math.Round(value * viewDpi / 96.0); }
        Font TypeAt(float size, bool bold)
        {
            var f = new Font(bold ? Language.HeadingFont : Language.BodyFont, size * viewDpi/96f, FontStyle.Regular, GraphicsUnit.Pixel);
            viewFonts.Add(f); return f;
        }
        void SetViewDpi(int dpi)
        {
            if (viewDpi == dpi) return;
            var old = viewFonts.ToArray(); viewFonts.Clear();
            viewDpi = dpi;
            surface.Font = TypeAt(14,false);
            brand.Font = TypeAt(25,true); product.Font = TypeAt(16,false);
            inputTitle.Font = libraryTitle.Font = TypeAt(20,true);
            field.Font = TypeAt(15,false);
            foreach (var button in new Control[]{settings,paste,folder,reveal,update,audioMode,videoMode}) button.Font = TypeAt(14,true);
            version.Font = TypeAt(12,false);
            surface.Radius = D(13);
            foreach(var f in old) f.Dispose();
        }
        static int TextWidth(Control c)
        {
            return TextRenderer.MeasureText(c.Text, c.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        }
        int ActionWidth(Control c)
        {
            var b=c as SurfaceButton;
            return TextWidth(c) + D(b!=null && b.Symbol!=null ? 51 : 30);
        }
        void ArrangeView()
        {
            if (!viewReady || placing || WindowState == FormWindowState.Minimized || viewport.Width < 1) return;
            placing = true;
            surface.SuspendLayout();
            try {
                // Reserve a scrollbar gutter only when content exceeds the available height.
                int height = PlaceContent(viewport.Width,viewport.Height);
                int width = viewport.Width;
                if (height > viewport.Height) {
                    width -= Math.Max(SystemInformation.VerticalScrollBarWidth,D(17));
                    height = PlaceContent(width,viewport.Height);
                }
                surface.Size = new Size(Math.Max(MinimumPageWidth(),width),height);
                viewport.PerformLayout();
                surface.Invalidate();
            } finally { surface.ResumeLayout(false); placing = false; }
        }
        int MinimumPageWidth() { return Math.Max(D(240),TextWidth(monitor)+D(80)); }
        int PlaceContent(int available, int screenHeight)
        {
            int width = Math.Max(MinimumPageWidth(),available);
            bool compact = width < D(540) || screenHeight < D(505);
            int outer = compact ? D(12) : D(24), pad = compact ? D(12) : D(18), gap = D(8);
            int left=outer+pad, right=width-left, inner=right-left;
            int row=Math.Max(D(36), paste.Font.Height+D(14)), small=Math.Max(D(30), folder.Font.Height+D(9));
            int header = compact ? D(62) : D(74), mark = compact ? D(33) : D(42);
            surface.Header = new Rectangle(0,0,width,header);
            brandMark.SetBounds(outer,(header-mark)/2,mark,mark);
            int bx=brandMark.Right+D(9), bw=TextWidth(brand)+D(4);
            brand.SetBounds(bx,0,bw,header);
            int sw=ActionWidth(settings);
            settings.SetBounds(width-outer-sw,(header-small)/2,sw,small);
            product.Visible = settings.Left-brand.Right >= TextWidth(product)+D(16);
            product.SetBounds(brand.Right+D(9),0,TextWidth(product)+D(4),header);
            int top=header+outer, y=top+pad, titleH=inputTitle.Font.Height+D(6);
            inputTitle.SetBounds(left,y,inner,titleH); y+=titleH+D(4);
            int statusHeight=TextRenderer.MeasureText(status.Text,status.Font,new Size(Math.Max(1,inner-D(3)),Int32.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height+D(3);
            status.SetBounds(left,y,inner,statusHeight); y+=statusHeight+D(10);
            int hintWidth=TextRenderer.MeasureText(Language.T("YouTube bağlantısını yapıştır", "Paste a YouTube link"),field.Font).Width+D(20);
            int pw=ActionWidth(paste); bool split = inner-pw-gap<hintWidth;
            int inputW = split ? inner : inner-pw-gap;
            surface.FieldFrame = new Rectangle(left,y,inputW,row);
            field.SetBounds(left+D(10),y+(row-field.PreferredHeight)/2,inputW-D(20),field.PreferredHeight);
            paste.SetBounds(split ? left : right-pw, split ? y+row+gap : y, split ? inner : pw,row);
            y=paste.Bottom+D(12);
            int aw=ActionWidth(audioMode), vw=ActionWidth(videoMode);
            audioMode.SetBounds(left,y,aw,small); videoMode.SetBounds(left+aw+D(3),y,vw,small);
            int mw=Math.Max(TextWidth(monitor)+D(32),monitor.GetPreferredSize(Size.Empty).Width+D(4));
            if(right-videoMode.Right >= mw+gap) monitor.SetBounds(right-mw,y,mw,small);
            else { y+=small+D(4); monitor.SetBounds(left,y,inner,Math.Max(small,monitor.GetPreferredSize(new Size(inner,0)).Height)); }
            y=monitor.Bottom+pad;
            surface.InputCard=new Rectangle(outer,top,width-2*outer,y-top);

            top=y+(compact?D(10):D(16)); y=top+pad;
            int fw=ActionWidth(folder), rw=ActionWidth(reveal);
            bool actionsBelow=inner < TextWidth(libraryTitle)+fw+rw+3*gap;
            libraryTitle.SetBounds(left,y,actionsBelow?inner:inner-fw-rw-2*gap,Math.Max(small,titleH));
            if(actionsBelow) y=libraryTitle.Bottom+gap;
            int actionX=actionsBelow?left:right-fw-rw-gap;
            reveal.SetBounds(actionX,y,rw,small);
            if(actionX+rw+gap+fw>right) folder.SetBounds(left,reveal.Bottom+gap,fw,small);
            else folder.SetBounds(reveal.Right+gap,y,fw,small);
            y=Math.Max(libraryTitle.Bottom,folder.Bottom)+gap;
            int footer=small+2*outer;
            int listHeight=Math.Max(compact?D(45):D(66),screenHeight-y-pad-footer);
            history.SetBounds(left,y,inner,listHeight);
            emptyHistory.Bounds=history.Bounds;
            y+=listHeight+pad;
            surface.LibraryCard=new Rectangle(outer,top,width-2*outer,y-top);
            int uw=ActionWidth(update);
            version.SetBounds(outer,y+outer/2,TextWidth(version)+D(4),small);
            int ux=width-outer-uw;
            update.SetBounds(ux, ux<version.Right+gap ? version.Bottom+gap : version.Top,uw,small);
            return Math.Max(screenHeight,update.Bottom+outer);
        }
        void ApplyMonitorDpi(ref Message m)
        {
            var suggested=(NativeRect)Marshal.PtrToStructure(m.LParam,typeof(NativeRect));
            SetViewDpi((int)(m.WParam.ToInt64() & 0xffff));
            var bounds=Rectangle.FromLTRB(suggested.Left,suggested.Top,suggested.Right,suggested.Bottom);
            if(WindowState==FormWindowState.Normal) {
                var area=Screen.FromRectangle(bounds).WorkingArea;
                bounds.Size=new Size(Math.Min(bounds.Width,area.Width),Math.Min(bounds.Height,area.Height));
                bounds.Location=new Point(Math.Max(area.Left,Math.Min(bounds.Left,area.Right-bounds.Width)),
                    Math.Max(area.Top,Math.Min(bounds.Top,area.Bottom-bounds.Height)));
                Bounds=bounds;
            }
            ArrangeView();
        }
        [StructLayout(LayoutKind.Sequential)] struct NativeRect { public int Left,Top,Right,Bottom; }
        protected override void Dispose(bool disposing)
        {
            if (disposing && brandMark.Image != null) { brandMark.Image.Dispose(); brandMark.Image=null; }
            base.Dispose(disposing);
            if (disposing) { foreach(var f in viewFonts) f.Dispose(); viewFonts.Clear(); }
        }
    }
}
