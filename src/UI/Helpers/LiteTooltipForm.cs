using LiteMonitor.src.Core;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI.Helpers;

internal sealed class LiteTooltipForm : Form
{
    private MetricItem[]? _data;
    private Settings? _cfg;

    public LiteTooltipForm()
    {
        Text="PulseBar Details";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(22,29,30);
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80; return cp; }
    }

    internal void SetData(MetricItem[] data, Settings cfg, int dpi, Rectangle target, Point cursor)
    {
        _data = data;
        _cfg = cfg;
        var area = Screen.FromRectangle(target).WorkingArea;
        var design=DesignSize(data);
        int w=design.Width,H=design.Height;
        float scale = Math.Min(dpi/96f * Math.Clamp(cfg.HoverScalePercent,70,150)/100f,
            Math.Min((area.Width-16f)/w,(area.Height-16f)/H));
        var size = new Size((int)(w*scale),(int)(H*scale));
        if (size != Size || !Visible)
        {
            bool vertical = target.Height > target.Width;
            int gap = (int)(6*scale);
            int x = vertical ? (target.Left > area.Left+area.Width/2 ? target.Left-size.Width-gap : target.Right+gap)
                             : cursor.X-size.Width/2;
            int y = vertical ? cursor.Y-size.Height/2
                             : (target.Top > area.Top+area.Height/2 ? target.Top-size.Height-gap : target.Bottom+gap);
            Bounds = new Rectangle(Math.Clamp(x,area.Left+4,area.Right-4-size.Width),
                Math.Clamp(y,area.Top+4,area.Bottom-4-size.Height),size.Width,size.Height);
            Corners(this,12*scale);
        }
        if (Visible) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_cfg != null && _data != null) Draw(e.Graphics, ClientSize, _cfg, _data);
    }

    internal static Size DesignSize(MetricItem[] data)
    {
        int top = data.Length>0 && data[0].Key=="DASH.Uptime" ? 1 : 0;
        int count = data.Length-top;
        int cols = count>12 ? 2 : 1;
        int width = data.Any(m=>m.Key is "DASH.IP" or "DASH.HOST" or "DASH.Time") ? 264 : 228;
        return new(width*cols, (top==1 ? 63 : 12) + ((count+cols-1)/cols)*(cols==1 ? 39 : 34)+12);
    }

    internal static void Draw(Graphics g, Size size, Settings cfg, MetricItem[] data)
    {
        Size design=DesignSize(data);
        int w=design.Width, h=design.Height;
        var saved = g.Save();
        Prepare(g,size,w,h);
        Color main = Color.FromArgb(240,246,245), secondary = Color.FromArgb(165,184,183);
        Color green = Color.FromArgb(89,234,197);
        Box(g,new(.5f,.5f,w-1,h-1),12,Color.FromArgb(22,29,30),Color.FromArgb(61,78,79));
        bool zh = cfg.Language.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        using var line = new Pen(Color.FromArgb(49,63,63));
        int start=0;
        if (data.Length>0 && data[0].Key=="DASH.Uptime")
        {
            Symbol(g,"time",27,28,green);
            Label(g,zh ? "已开机" : "Uptime",47,28,65,14,secondary);
            Label(g,TextValue(data[0]),106,28,w-124,15,main,false,StringAlignment.Far);
            if (data.Length>1) g.DrawLine(line,17,56,w-17,56);
            start=1;
        }
        int count=data.Length-start;
        bool two=count>12;
        int rows=two ? (count+1)/2 : count;
        int width=two ? w/2 : w;
        int step=two ? 34 : 39;
        if (two) g.DrawLine(line,width,start==0 ? 16 : 67,width,h-16);
        for (int i=0;i<count;i++)
        {
            int row=i%rows, x=(i/rows)*width;
            int y=(start==0 ? 12 : 63)+step*row+step/2;
            var item=data[i+start];
            string key=item.Key;
            if (row>0 && Section(key)!=Section(data[i+start-1].Key))
                g.DrawLine(line,x+17,y-step/2,x+width-17,y-step/2);
            string label=MetricCatalog.Name(key,zh);
            Label(g,label,x+17,y,96,14.5f,Color.FromArgb(218,230,229));
            if (key.StartsWith("DASH."))
            {
                Label(g,TextValue(item),x+94,y,width-109,14,main,false,StringAlignment.Far);
                continue;
            }
            var v=item.Value is float value && float.IsFinite(value) ? item.Value : null;
            bool warm=key.EndsWith(".Temp") && v>=(key=="DISK.Temp" ? 50 : 60);
            string number=v.HasValue ? MetricUtils.GetValueStr(key,v,false) : "—";
            string unit=v.HasValue ? MetricUtils.GetUnitStr(key,v,MetricUtils.UnitContext.Panel).Trim() : "";
            Color color=warm ? Amber : MetricUtils.GetType(key)==MetricType.DataSpeed ? Ice : main;
            Label(g,number,x+width-123,y,65,18,color,true,StringAlignment.Far,true);
            Label(g,unit,x+width-51,y+1,46,13,secondary,true,StringAlignment.Near,true);
        }
        g.Restore(saved);
    }

    private static int Section(string key) => key switch
    {
        "DISK.Temp" => 3,
        _ => MetricCatalog.Group(key)
    };
    private static string TextValue(MetricItem m) => string.IsNullOrWhiteSpace(m.TextValue) ? "—" : m.TextValue;
}
