using System.Drawing.Drawing2D;
using System.Drawing.Text;
using LiteMonitor.src.Core;

namespace LiteMonitor;

/// <summary>Two-row text layout for the horizontal Windows taskbar.</summary>
internal static class DialStrip
{
    internal static readonly string[] Keys =
        ["CPU.Temp", "CPU.Power", "GPU.Load", "GPU.Power", "MEM.Load", "DISK.Temp", "NET.Up", "NET.Down"];
    private static readonly int[] Edges = [0, 162, 324, 486, 640];
    private static readonly Color Ice = Color.FromArgb(122, 218, 253);
    private static readonly Color Lilac = Color.FromArgb(193, 165, 255);
    private static readonly Color Mint = Color.FromArgb(128, 229, 201);
    private static readonly Color Amber = Color.FromArgb(255, 207, 142);
    private static readonly Color White = Color.FromArgb(246, 248, 255);
    private static readonly Color Unit = Color.FromArgb(199, 212, 232);

    internal static bool Matches(List<Column> cols)
    {
        if (cols.Count==0) return false;
        for (int i=0;i<cols.Count;i++)
        {
            var col=cols[i];
            if (!MetricCatalog.All.Contains(col.Top?.Key)) return false;
            if (col.Bottom==null ? i!=cols.Count-1 : !MetricCatalog.All.Contains(col.Bottom.Key)) return false;
        }
        return true;
    }

    // Preserve the original pixel grid at four columns. Every other count grows by one pair.
    private static int EdgeAt(int i,int count) => count==4 ? Edges[i] : 160*i;

    internal static int Layout(List<Column> cols, int height, int maxWidth=int.MaxValue)
    {
        int count=cols.Count;
        int width=Math.Min(maxWidth,height*2*count);
        for (int i=0;i<count;i++)
        {
            int x=EdgeAt(i,count)*width/(160*count), next=EdgeAt(i+1,count)*width/(160*count);
            var col=cols[i];
            col.ColumnWidth=next-x;
            col.Bounds=new Rectangle(x,0,next-x,height);
            col.BoundsTop=col.Bottom==null ? col.Bounds : new Rectangle(x,0,next-x,height/2);
            col.BoundsBottom=col.Bottom==null ? Rectangle.Empty : new Rectangle(x,height/2,next-x,height-height/2);
        }
        return width;
    }

    internal static void Paint(Graphics g, List<Column> cols, Size size)
    {
        if (size.Width < 1 || size.Height < 1 || cols.Count==0) return;
        var saved = g.Save();
        try
        {
            int span=cols.Count*160;
            g.ScaleTransform(size.Width/(float)span, size.Height/80f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var bg = new LinearGradientBrush(new Rectangle(-1,-1,span+2,82), Color.Black, Color.Black, 14f);
            bg.InterpolationColors = new ColorBlend {
                Colors = [Color.FromArgb(23,40,60),Color.FromArgb(30,27,49),Color.FromArgb(37,31,56),Color.FromArgb(19,40,59)],
                Positions = [0, .33f, .67f, 1]
            };
            g.FillRectangle(bg, -1, -1, span+2, 82);
            using var divider = new Pen(Color.FromArgb(39, Color.White));
            for (int j = 1; j < cols.Count; ++j) g.DrawLine(divider, EdgeAt(j,cols.Count), 15, EdgeAt(j,cols.Count), 65);
            for (int i = 0; i < cols.Count; i++)
            {
                var col = cols[i];
                int x = EdgeAt(i,cols.Count);
                if (col.Bottom==null) Single(g,col.Top!,x,40);
                else if (col.Top!.Key == "CPU.Temp" && col.Bottom!.Key == "CPU.Power")
                    Pair(g, col, x, Ice, "CPU");
                else if (col.Top.Key == "GPU.Load" && col.Bottom!.Key == "GPU.Power")
                    Pair(g, col, x, Lilac, "GPU");
                else if (col.Top.Key == "MEM.Load" && col.Bottom!.Key == "DISK.Temp")
                    Pair(g, col, x, Mint, null);
                else if (col.Top.Key == "NET.Up" && col.Bottom!.Key == "NET.Down")
                    Network(g, col, x);
                else
                {
                    // Separate labels keep swapped cards legible even when both values share a unit.
                    Single(g,col.Top,x,23);
                    Single(g,col.Bottom!,x,57);
                }
            }
        }
        finally { g.Restore(saved); }
    }

    private static Pen Stroke(Color c, float width) => new(c, width)
    {
        StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
    };

    private static void Text(Graphics g, string text, float x, float y, float w, float px,
        Color color, StringAlignment align, string family = "Segoe UI Semibold")
    {
        using var font = new Font(family, px, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var fmt = (StringFormat)StringFormat.GenericTypographic.Clone();
        fmt.Alignment = align;
        fmt.LineAlignment = StringAlignment.Center;
        fmt.FormatFlags |= StringFormatFlags.NoWrap;
        float width = g.MeasureString(text, font, int.MaxValue, fmt).Width;
        var state = g.Save();
        g.TranslateTransform(x, y);
        if (width > w) g.ScaleTransform(w/width, 1);
        g.DrawString(text, font, brush, new RectangleF(0, -18, Math.Max(width,w), 36), fmt);
        g.Restore(state);
    }

    private static void Readout(Graphics g, MetricItem m, float left, float anchor, float y,
        float px, float unitSize, float unitWidth)
    {
        float sample=m.Value ?? float.NaN;
        bool hasData = float.IsFinite(sample);
        var value = hasData ? MetricUtils.GetValueStr(m.Key, sample, showEstimate: false) : "—";
        var unit = MetricUtils.GetUnitStr(m.Key, sample, MetricUtils.UnitContext.Panel);
        unit = MetricUtils.GetDisplayUnit(m.Key, unit, m.BoundConfig?.UnitTaskbar);
        Text(g, value, left, y, anchor-left, px, White, StringAlignment.Far);
        if (hasData)
            Text(g, unit, anchor+3, y+2, unitWidth, unitSize, Unit, StringAlignment.Near);
    }

    private static void Single(Graphics g, MetricItem item, int x, int y)
    {
        bool zh = LanguageManager.CurrentLang.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        var tint=src.UI.PanelArt.Accent(item.Key);
        if (item.Key.StartsWith("DASH."))
        {
            string text=string.IsNullOrWhiteSpace(item.TextValue) ? "—" : item.TextValue;
            if (item.Key=="DASH.Time" && text.Contains(' ')) text=text[(text.LastIndexOf(' ')+1)..];
            Text(g,text,x+7,y,140,19,tint,StringAlignment.Center,zh ? "Microsoft YaHei UI" : "Segoe UI");
            return;
        }
        string label=MetricCatalog.Compact(item.Key,zh);
        Text(g,label,x+8,y,41,16,tint,StringAlignment.Near,zh ? "Microsoft YaHei UI" : "Segoe UI");
        bool wide=MetricUtils.GetType(item.Key) is MetricType.DataSpeed or MetricType.RPM or MetricType.FPS;
        Readout(g,item,x+50,x+(wide ? 102 : 111),y,22,15,wide ? 45 : 36);
    }

    private static void Pair(Graphics g, Column col, int x, Color tint, string? sharedLabel)
    {
        if (sharedLabel != null)
            Text(g,sharedLabel,x+10,40,44,20,tint,StringAlignment.Center);
        else
        {
            bool zh = LanguageManager.CurrentLang.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
            string face = zh ? "Microsoft YaHei UI" : "Segoe UI Semibold";
            Text(g,zh ? "内存" : "RAM",x+10,23,44,19,tint,StringAlignment.Center,face);
            Text(g,zh ? "磁盘" : "Disk",x+10,57,44,19,tint,StringAlignment.Center,face);
        }
        Readout(g,col.Top!,x+57,x+120,23,24,16,31);
        Readout(g,col.Bottom!,x+57,x+120,57,24,16,31);
    }

    private static void Network(Graphics g, Column col, int x)
    {
        using var pen=Stroke(Amber,2);
        for(int k=0;k<2;k++)
        {
            int y=k==0?23:57, direction=k==0?-1:1;
            int cx=x+22, tip=y+direction*8;
            g.DrawLine(pen,cx,y-direction*8,cx,tip);
            g.DrawLine(pen,cx-6,tip-direction*6,cx,tip);
            g.DrawLine(pen,cx+6,tip-direction*6,cx,tip);
            Readout(g,k==0?col.Top!:col.Bottom!,x+35,x+101,y,24,16,45);
        }
    }
}
