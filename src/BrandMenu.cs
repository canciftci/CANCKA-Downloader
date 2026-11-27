using System.Drawing;
using System.Windows.Forms;

namespace CanckaDownloader
{
    internal sealed class BrandMenu : ContextMenuStrip
    {
        sealed class MenuColors : ProfessionalColorTable
        {
            static readonly Color Selected = Color.FromArgb(45,85,70);
            public override Color ToolStripDropDownBackground { get { return BrandWindow.Pine; } }
            public override Color MenuBorder { get { return Color.FromArgb(86,119,99); } }
            public override Color MenuItemBorder { get { return Selected; } }
            public override Color MenuItemSelected { get { return Selected; } }
            public override Color MenuItemSelectedGradientBegin { get { return Selected; } }
            public override Color MenuItemSelectedGradientEnd { get { return Selected; } }
            public override Color SeparatorDark { get { return Color.FromArgb(66,98,83); } }
            public override Color SeparatorLight { get { return BrandWindow.Pine; } }
            public override Color ImageMarginGradientBegin { get { return BrandWindow.Pine; } }
            public override Color ImageMarginGradientMiddle { get { return BrandWindow.Pine; } }
            public override Color ImageMarginGradientEnd { get { return BrandWindow.Pine; } }
            public override Color CheckBackground { get { return Selected; } }
            public override Color CheckSelectedBackground { get { return Selected; } }
        }
        sealed class MenuRenderer : ToolStripProfessionalRenderer
        {
            public MenuRenderer() : base(new MenuColors()) { RoundedEdges = false; }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                if (e.Item.Enabled) e.TextColor = e.Item is ToolStripLabel ? Color.FromArgb(193,234,171) : BrandWindow.LightInk;
                base.OnRenderItemText(e);
            }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = BrandWindow.LightInk; base.OnRenderArrow(e);
            }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                var b=e.ImageRectangle;
                using(var pen=new Pen(Color.FromArgb(191,238,151),2))
                    e.Graphics.DrawLines(pen,new[]{new Point(b.Left+b.Width/6,b.Top+b.Height/2),
                        new Point(b.Left+b.Width*2/5,b.Top+b.Height*3/4),new Point(b.Right-b.Width/8,b.Top+b.Height/4)});
            }
        }
        readonly Font menuFont = new Font(Language.BodyFont,10);
        public BrandMenu()
        {
            Font = menuFont;
            ShowCheckMargin = false;
            Opening += delegate {
                Renderer = SystemInformation.HighContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() : new MenuRenderer();
                foreach (ToolStripItem item in Items) {
                    item.Padding=new Padding(5,4,8,4);
                    var parent=item as ToolStripMenuItem;
                    if(parent!=null && parent.HasDropDownItems) parent.DropDown.Renderer=Renderer;
                }
            };
        }
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if(disposing) menuFont.Dispose();
        }
    }
}
