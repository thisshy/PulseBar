using LiteMonitor.src.Core;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI.Helpers;

internal sealed class LiteTooltipForm : Form
{
    private readonly Motion _entry;
    private bool _fromBottom;
    private float _radius=12;
    private MetricItem[]? _data;
    private Settings? _cfg;

    public LiteTooltipForm()
    {
        _entry=new Motion(RevealPopup);
        Text="PulseBar Details";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Surface;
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
            _fromBottom=target.Top>area.Top+area.Height/2;
            bool vertical = target.Height > target.Width;
            int gap = (int)(6*scale);
            int x = vertical ? (target.Left > area.Left+area.Width/2 ? target.Left-size.Width-gap : target.Right+gap)
                             : cursor.X-size.Width/2;
            int y = vertical ? cursor.Y-size.Height/2
                             : (target.Top > area.Top+area.Height/2 ? target.Top-size.Height-gap : target.Bottom+gap);
            Bounds = new Rectangle(Math.Clamp(x,area.Left+4,area.Right-4-size.Width),
                Math.Clamp(y,area.Top+4,area.Bottom-4-size.Height),size.Width,size.Height);
            _radius=12*scale;
            if(Visible) Corners(this,_radius);
        }
        if (Visible) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_cfg==null || _data==null) return;
        Draw(e.Graphics,ClientSize,_cfg,_data);
    }

    private void RevealPopup()
    {
        if(IsDisposed || Disposing) return;
        float ratio=_entry.Ease;
        float width=42+(Width-42)*ratio, height=16+(Height-16)*ratio;
        using var mask=Round((Width-width)/2,_fromBottom ? Height-height : 0,width,height,
            _radius+(1-ratio)*8);
        Region=new Region(mask);
        Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) { BackColor=Surface; _entry.Start(155); }
        else _entry?.Stop();
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing) _entry?.Dispose();
        base.Dispose(disposing);
    }

    internal static Size DesignSize(MetricItem[] data) => Measure(data).Size;

    // The uptime header spans both columns. Split the rest as evenly as possible
    // without separating adjacent readings from the same CPU or GPU block.
    internal static (Size Size,int LeftCount) Measure(MetricItem[] data)
    {
        int top=data.Length>0 && data[0].Key=="DASH.Uptime" ? 1 : 0;
        int count=data.Length-top;
        bool two=count>12;
        int left=count;
        if(two)
        {
            int middle=(count+1)/2;
            left=middle;
            string block=MetricCatalog.HoverBlock(data[top+middle].Key);
            if (MetricCatalog.HoverBlock(data[top+middle-1].Key)==block)
            {
                int first=middle-1, end=middle+1;
                while(first>0 && MetricCatalog.HoverBlock(data[top+first-1].Key)==block) first--;
                while(end<count && MetricCatalog.HoverBlock(data[top+end].Key)==block) end++;
                left=count-first<end ? first : end;
            }
        }
        int width=data.Any(m=>m.Key is "DASH.IP" or "DASH.HOST" or "DASH.Time") ? 276 : 242;
        int rows=Math.Max(left,count-left);
        return (new Size(width*(two?2:1), (top==1?63:12)+rows*(two?34:39)+12),left);
    }

    internal static void Draw(Graphics g, Size size, Settings cfg, MetricItem[] data)
    {
        var (design,left)=Measure(data);
        int w=design.Width, h=design.Height;
        var saved = g.Save();
        Prepare(g,size,w,h);
        Color main=Title, secondary=Muted;
        Color green=Mint;
        Box(g,new(.5f,.5f,w-1,h-1),12,Surface,Edge);
        bool zh = cfg.Language.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        using var line = new Pen(Edge);
        int start=0;
        if (data.Length>0 && data[0].Key=="DASH.Uptime")
        {
            Box(g,new(9,9,w-18,39),9,Sheet);
            Symbol(g,"time",28,28,green);
            Label(g,zh ? "已开机" : "Uptime",47,28,65,14,secondary);
            Label(g,TextValue(data[0]),106,28,w-124,15,main,false,StringAlignment.Far);
            if (data.Length>1) g.DrawLine(line,17,56,w-17,56);
            start=1;
        }
        int count=data.Length-start;
        bool two=count>12;
        int width=two ? w/2 : w;
        int step=two ? 34 : 39;
        if (two) g.DrawLine(line,width,start==0 ? 16 : 67,width,h-16);
        for (int i=0;i<count;i++)
        {
            int row=i<left ? i : i-left, x=i<left ? 0 : width;
            int y=(start==0 ? 12 : 63)+step*row+step/2;
            var item=data[i+start];
            string key=item.Key;
            if (row>0 && Section(key)!=Section(data[i+start-1].Key))
                g.DrawLine(line,x+17,y-step/2,x+width-17,y-step/2);
            string label=MetricCatalog.Name(key,zh);
            Box(g,new(x+12,y-3,6,6),3,Accent(key));
            Label(g,label,x+25,y,99,13.5f,Title);
            if (key.StartsWith("DASH."))
            {
                Label(g,TextValue(item),x+117,y,width-131,13,main,false,StringAlignment.Far);
                continue;
            }
            var v=item.Value is float value && float.IsFinite(value) ? item.Value : null;
            bool warm=key.EndsWith(".Temp") && v>=(key=="DISK.Temp" ? 50 : 60);
            string number=v.HasValue ? MetricUtils.GetValueStr(key,v,false) : "—";
            string unit=v.HasValue ? MetricUtils.GetUnitStr(key,v,MetricUtils.UnitContext.Panel).Trim() : "";
            Color color=warm ? Amber : MetricUtils.GetType(key)==MetricType.DataSpeed ? Ice : main;
            Label(g,number,x+width-122,y,65,17.5f,color,true,StringAlignment.Far,true);
            Label(g,unit,x+width-50,y+1,45,12.5f,secondary,false,StringAlignment.Near,true);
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
