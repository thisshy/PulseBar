using System.Drawing.Drawing2D;
using System.Drawing.Text;
using LiteMonitor.src.Core;
using Art=LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor;

/// <summary>Two-row text layout for the horizontal Windows taskbar.</summary>
internal static class DialStrip
{
    internal static readonly string[] Keys =
        ["CPU.Temp", "CPU.Power", "GPU.Load", "GPU.Power", "MEM.Load", "DISK.Temp", "NET.Up", "NET.Down"];
    private const int ColumnWidth = 144;
    private const int DesignHeight = 80;
    private static Color Ice => Art.Light ? Art.Ice : Color.FromArgb(122, 218, 253);
    private static Color Lilac => Art.Light ? Art.Lilac : Color.FromArgb(193, 165, 255);
    private static Color Mint => Art.Light ? Art.Mint : Color.FromArgb(128, 229, 201);
    private static Color Amber => Art.Light ? Art.Amber : Color.FromArgb(255, 207, 142);
    private static Color White => Art.Light ? Art.Title : Color.FromArgb(246, 248, 255);
    private static Color Unit => Art.Light ? Art.Muted : Color.FromArgb(199, 212, 232);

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

    internal static int Layout(List<Column> cols, int height, int maxWidth=int.MaxValue, float fontScale=1f)
    {
        int count=cols.Count;
        int width = Math.Min(maxWidth, (int)MathF.Round(height * ColumnWidth * count * fontScale / DesignHeight, MidpointRounding.AwayFromZero));
        for (int i=0;i<count;i++)
        {
            int x=i*width/count, next=(i+1)*width/count;
            var col=cols[i];
            col.ColumnWidth=next-x;
            col.Bounds=new Rectangle(x,0,next-x,height);
            col.BoundsTop=col.Bottom==null ? col.Bounds : new Rectangle(x,0,next-x,height/2);
            col.BoundsBottom=col.Bottom==null ? Rectangle.Empty : new Rectangle(x,height/2,next-x,height-height/2);
        }
        return width;
    }

    internal static void Paint(Graphics g, List<Column> cols, Size size, float fontScale=1f)
    {
        if (size.Width < 1 || size.Height < 1 || cols.Count==0) return;
        var saved = g.Save();
        try
        {
            int span=cols.Count*ColumnWidth;
            g.ScaleTransform(size.Width/(float)span, size.Height/(float)DesignHeight);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var bg = new LinearGradientBrush(new Rectangle(-1,-1,span+2,82), Color.Black, Color.Black, 14f);
            bg.InterpolationColors = new ColorBlend {
                Colors = Art.Light ? [Color.FromArgb(230,245,253),Color.FromArgb(244,242,255),Color.FromArgb(240,247,254),Color.FromArgb(229,245,248)] : [Color.FromArgb(23,40,60),Color.FromArgb(30,27,49),Color.FromArgb(37,31,56),Color.FromArgb(19,40,59)],
                Positions = [0, .33f, .67f, 1]
            };
            g.FillRectangle(bg, -1, -1, span+2, 82);
            using var divider = new Pen(Color.FromArgb(42, White));
            for (int j = 1; j < cols.Count; ++j) g.DrawLine(divider, j*ColumnWidth, 15, j*ColumnWidth, 65);
            // Layout already scaled the column widths. Scale the contents vertically too,
            // keeping the background fixed and using the outer margins for larger text.
            var rows = new Rows(fontScale);
            g.ScaleTransform(1, fontScale);
            for (int i = 0; i < cols.Count; i++)
            {
                var col = cols[i];
                int x = i*ColumnWidth;
                if (col.Bottom==null) Single(g,col.Top!,x,rows.Center);
                else if (col.Top!.Key == "CPU.Temp" && col.Bottom!.Key == "CPU.Power")
                    Pair(g, col, x, rows, Ice, "CPU");
                else if (col.Top.Key == "GPU.Load" && col.Bottom!.Key == "GPU.Power")
                    Pair(g, col, x, rows, Lilac, "GPU");
                else if (col.Top.Key == "MEM.Load" && col.Bottom!.Key == "DISK.Temp")
                    Pair(g, col, x, rows, Mint, null);
                else if (col.Top.Key == "NET.Up" && col.Bottom!.Key == "NET.Down")
                    Network(g, col, x, rows);
                else
                {
                    // Separate labels keep swapped cards legible even when both values share a unit.
                    Single(g,col.Top,x,rows.Top);
                    Single(g,col.Bottom!,x,rows.Bottom);
                }
            }
        }
        finally { g.Restore(saved); }
    }

    private readonly record struct Rows(float Scale)
    {
        public float Center => DesignHeight / (2 * Scale);
        private float Offset => Math.Clamp(17 * Scale, 17, 20) / Scale;
        public float Top => Center - Offset;
        public float Bottom => Center + Offset;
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

    private static void Single(Graphics g, MetricItem item, int x, float y)
    {
        bool zh = LanguageManager.CurrentLang.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        var tint=src.UI.PanelArt.Accent(item.Key);
        if (item.Key.StartsWith("DASH."))
        {
            string text=string.IsNullOrWhiteSpace(item.TextValue) ? "—" : item.TextValue;
            if (item.Key=="DASH.Time" && text.Contains(' ')) text=text[(text.LastIndexOf(' ')+1)..];
            Text(g,text,x+5,y,ColumnWidth-10,19,tint,StringAlignment.Center,zh ? "Microsoft YaHei UI" : "Segoe UI");
            return;
        }
        string label=MetricCatalog.Compact(item.Key,zh);
        Text(g,label,x+4,y,40,16,tint,StringAlignment.Near,zh ? "Microsoft YaHei UI" : "Segoe UI");
        bool wide=MetricUtils.GetType(item.Key) is MetricType.DataSpeed or MetricType.RPM or MetricType.FPS;
        Readout(g,item,x+48,x+(wide ? 96 : 103),y,22,15,wide ? 42 : 35);
    }

    private static void Pair(Graphics g, Column col, int x, Rows rows, Color tint, string? sharedLabel)
    {
        if (sharedLabel != null)
            Text(g,sharedLabel,x+7,rows.Center,44,20,tint,StringAlignment.Center);
        else
        {
            bool zh = LanguageManager.CurrentLang.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
            string face = zh ? "Microsoft YaHei UI" : "Segoe UI Semibold";
            Text(g,zh ? "内存" : "RAM",x+7,rows.Top,44,19,tint,StringAlignment.Center,face);
            Text(g,zh ? "磁盘" : "Disk",x+7,rows.Bottom,44,19,tint,StringAlignment.Center,face);
        }
        Readout(g,col.Top!,x+52,x+108,rows.Top,24,16,31);
        Readout(g,col.Bottom!,x+52,x+108,rows.Bottom,24,16,31);
    }

    private static void Network(Graphics g, Column col, int x, Rows rows)
    {
        using var pen=Stroke(Amber,2);
        for(int k=0;k<2;k++)
        {
            float y = k == 0 ? rows.Top : rows.Bottom;
            int direction = k == 0 ? -1 : 1;
            float cx = x + 17, tip = y + direction * 8;
            g.DrawLine(pen,cx,y-direction*8,cx,tip);
            g.DrawLine(pen,cx-6,tip-direction*6,cx,tip);
            g.DrawLine(pen,cx+6,tip-direction*6,cx,tip);
            Readout(g,k==0?col.Top!:col.Bottom!,x+28,x+94,y,24,16,45);
        }
    }
}
