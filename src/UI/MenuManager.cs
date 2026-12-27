using LiteMonitor.src.Core;
using LiteMonitor.src.UI;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor;

public static class MenuManager
{
    // The taskbar and tray share one icon column. WinForms' image margin does not
    // always scale with the menu font, so place both columns in the full row.
    private const TextFormatFlags LabelFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
        TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;

    internal readonly record struct CommandLayout(int Dpi)
    {
        public float Scale => Dpi / 96f;
        public int IconCenter => (int)MathF.Round(16 * Scale);
        public int TextLeft => (int)MathF.Round(32 * Scale);
        public int RightInset => (int)MathF.Round(14 * Scale);
        public int WidthFor(int labelWidth) => TextLeft + labelWidth + RightInset;
        public Rectangle TextBounds(int width, int height) => new(TextLeft, 0, width - TextLeft - RightInset, height);
    }

    internal static ContextMenuStrip CreateMenu(bool choices)
    {
        var menu=new ContextMenuStrip {
            ShowImageMargin=false, ShowCheckMargin=choices, ShowItemToolTips=true,
            Renderer=new StripRenderer(choices), BackColor=Sheet, ForeColor=Title
        };
        menu.Opening+=(_,_)=>{
            menu.BackColor=Sheet;
            menu.ForeColor=Title;
            var layout = new CommandLayout(menu.DeviceDpi);
            int pad = (int)MathF.Round(6 * layout.Scale);
            int labelWidth = 0;
            foreach (var item in menu.Items.OfType<ToolStripMenuItem>())
            {
                item.Padding = new Padding(pad, pad, pad * 2, pad);
                if (!choices)
                    labelWidth = Math.Max(labelWidth, TextRenderer.MeasureText(item.Text, item.Font, Size.Empty, LabelFlags).Width);
            }
            if (!choices) menu.MinimumSize = new Size(layout.WidthFor(labelWidth), 0);
        };
        return menu;
    }

    private sealed class StripRenderer(bool choices) : ToolStripProfessionalRenderer
    {
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Sheet);
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen=new Pen(Edge);
            e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen=new Pen(Edge);
            int width = choices ? e.Item.Width : e.ToolStrip?.ClientSize.Width ?? e.Item.Width;
            int inset = choices ? 9 : (int)MathF.Round(8 * (e.ToolStrip?.DeviceDpi ?? 96) / 96f);
            e.Graphics.DrawLine(pen, inset, e.Item.Height / 2, width - inset, e.Item.Height / 2);
        }
        private static bool IsExit(ToolStripItem item) => item.Owner is ToolStrip owner && owner.Items.IndexOf(item)==4;
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor=!choices && IsExit(e.Item) ? Coral : e.Item.Selected ? Ice : Title;
            if (!choices && e.ToolStrip is { } strip)
            {
                var layout = new CommandLayout(strip.DeviceDpi);
                e.TextRectangle = layout.TextBounds(strip.ClientSize.Width, e.Item.Height);
                e.TextFormat = LabelFlags;
            }
            base.OnRenderItemText(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r=e.ImageRectangle;
            using var p=new Pen(Ice,Math.Max(1.6f,r.Width*.1f));
            e.Graphics.DrawLines(p,new PointF[]{new(r.X+r.Width*.14f,r.Y+r.Height*.5f),
                new(r.X+r.Width*.4f,r.Y+r.Height*.77f),new(r.X+r.Width*.89f,r.Y+r.Height*.24f)});
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var g=e.Graphics;
            var state=g.Save();
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int width = choices ? e.Item.Width : e.ToolStrip?.ClientSize.Width ?? e.Item.Width;
            if(e.Item.Selected) Box(g,new(4,1,width-8,e.Item.Height-2),7,Selected);
            if(!choices)
            {
                int i=e.Item.Owner?.Items.IndexOf(e.Item)??0;
                var layout = new CommandLayout(e.ToolStrip?.DeviceDpi ?? 96);
                g.TranslateTransform(layout.IconCenter, e.Item.Height / 2f);
                g.ScaleTransform(layout.Scale * .8f, layout.Scale * .8f);
                Symbol(g,i switch {0=>"dial",1=>"pulse",2=>"NET.Down",_=>"start"},0,0,
                    i switch {0=>Ice,1=>Lilac,2=>Mint,_=>Coral});
            }
            g.Restore(state);
        }
    }

    public static ContextMenuStrip Build(MainForm form, Settings cfg, UIController? ui, string? targetPage = null)
    {
        var menu = CreateMenu(false);
        menu.Items.Add(LanguageManager.T("Menu.SettingsPanel"), (Image?)null, (_, _) =>
        {
            if (Application.OpenForms.OfType<SettingsForm>().FirstOrDefault() is { } open)
            {
                if (targetPage != null) open.SwitchPage(targetPage);
                open.Activate();
                return;
            }
            using var settings = new SettingsForm(cfg, ui, form);
            if (targetPage != null) settings.SwitchPage(targetPage);
            settings.ShowDialog(form);
        });
        menu.Items.Add(LanguageManager.T("Menu.MonitorHistory"), (Image?)null,
            (_, _) => ShowHistory(cfg));
        menu.Items.Add(LanguageManager.T("Menu.Traffic"), (Image?)null,
            (_, _) => ShowTraffic(cfg));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(LanguageManager.T("Menu.Exit"), null, (_, _) => form.Close());
        return menu;
    }

    internal static void ShowHistory(Settings cfg) => ShowOnce(() => new HardwareTrendForm(cfg));
    internal static void ShowTraffic(Settings cfg) => ShowOnce(() => new TrafficHistoryForm(cfg));

    private static void ShowOnce<T>(Func<T> create) where T : Form
    {
        if (Application.OpenForms.OfType<T>().FirstOrDefault() is { } window)
        {
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }
        else create().Show();
    }
}
