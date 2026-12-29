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
    // Labels and values share one design size, regardless of column order or pairing.
    internal const float TextSize = 24;
    private const float UnitSize = 16;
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

    internal static void Paint(Graphics g, List<Column> cols, Size size, float fontScale=1f, int? memoryMode=null)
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
            using var paint=new Painter(g,memoryMode);
            for (int i = 0; i < cols.Count; i++)
            {
                var col = cols[i];
                int x = i*ColumnWidth;
                var top = col.Top!;
                if (col.Bottom is not { } bottom)
                    paint.Reading(top, x, rows.Center);
                else if (top.Key == "NET.Up" && bottom.Key == "NET.Down")
                    paint.Network(col, x, rows);
                else
                {
                    bool shared = (top.Key, bottom.Key) is ("CPU.Temp", "CPU.Power")
                        or ("GPU.Temp" or "GPU.Load", "GPU.Power");
                    if (shared) paint.Label(top, x, rows.Center);
                    paint.Reading(top, x, rows.Top, !shared);
                    paint.Reading(bottom, x, rows.Bottom, !shared);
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

    // Keep drawing resources local to one frame, even across changes of language or DPI.
    private sealed class Painter(Graphics g,int? memoryMode) : IDisposable
    {
        private Font? _numbers,_units,_labels,_dashboard;
        // Each label starts at the same device transform. Reuse it without accumulating rounding errors.
        private readonly Matrix origin = g.Transform;
        private readonly SolidBrush brush = new(Color.Black);
        private readonly StringFormat fmt = CreateFormat();
        private static StringFormat CreateFormat()
        {
            var value=StringFormat.GenericTypographic;
            value.LineAlignment=StringAlignment.Center;
            value.FormatFlags|=StringFormatFlags.NoWrap;
            return value;
        }
        public void Dispose()
        {
            _numbers?.Dispose();
            _units?.Dispose();
            _labels?.Dispose();
            _dashboard?.Dispose();
            origin.Dispose();
            brush.Dispose();
            fmt.Dispose();
        }
        private void Text(string text, float x, float y, float w, float px,
            Color color, StringAlignment align, string family = "Segoe UI Semibold")
        {
            var font=px switch
            {
                UnitSize => _units ??= new Font(family,px,GraphicsUnit.Pixel),
                19 => _dashboard ??= new Font(family,px,GraphicsUnit.Pixel),
                _ when family=="Microsoft YaHei UI" => _labels ??= new Font(family,px,GraphicsUnit.Pixel),
                _ => _numbers ??= new Font(family,px,GraphicsUnit.Pixel)
            };
            brush.Color=color;
            fmt.Alignment = align;
            float width = g.MeasureString(text, font, int.MaxValue, fmt).Width;
            g.TranslateTransform(x, y);
            if (width > w) g.ScaleTransform(w/width, 1);
            g.DrawString(text, font, brush, new RectangleF(0, -18, Math.Max(width,w), 36), fmt);
            g.Transform=origin;
        }

        private void Readout(MetricItem m, float left, float anchor, float y, float unitWidth)
        {
            float sample=m.Value ?? float.NaN;
            bool hasData = float.IsFinite(sample);
            var value = hasData ? MetricUtils.GetValueStr(m.Key, sample, showEstimate: false, memoryMode: memoryMode) : "—";
            Text(value, left, y, anchor-left, TextSize, White, StringAlignment.Far);
            if (!hasData) return;
            var unit = MetricUtils.GetUnitStr(m.Key, sample, MetricUtils.UnitContext.Panel,memoryMode);
            unit = MetricUtils.GetDisplayUnit(m.Key, unit, m.BoundConfig?.UnitTaskbar);
            if (unit.Length > 0)
                Text(unit.TrimStart(), anchor+3, y+2, unitWidth, UnitSize, Unit, StringAlignment.Near);
        }

        private static bool Chinese => LanguageManager.CurrentLang.StartsWith("zh",StringComparison.OrdinalIgnoreCase);

        internal void Label(MetricItem item, int x, float y)
        {
            string label = MetricCatalog.Compact(item.Key, Chinese);
            string face = label.Length > 0 && label[0] > 127 ? "Microsoft YaHei UI" : "Segoe UI Semibold";
            Text(label, x+4, y, 50, TextSize, Art.Accent(item.Key), StringAlignment.Center, face);
        }

        internal void Reading(MetricItem item, int x, float y, bool showLabel = true)
        {
            if (item.Key.StartsWith("DASH."))
            {
                string text=string.IsNullOrWhiteSpace(item.TextValue) ? "—" : item.TextValue;
                if (item.Key=="DASH.Time" && text.Contains(' ')) text=text[(text.LastIndexOf(' ')+1)..];
                Text(text,x+5,y,ColumnWidth-10,19,Art.Accent(item.Key),StringAlignment.Center,Chinese ? "Microsoft YaHei UI" : "Segoe UI");
                return;
            }
            if (showLabel) Label(item, x, y);
            bool wide = MetricUtils.GetType(item.Key) is MetricType.DataSpeed or MetricType.RPM or MetricType.FPS;
            Readout(item, x+58, x+(wide ? 104 : 110), y, wide ? 34 : 28);
        }

        internal void Network(Column col, int x, Rows rows)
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
                Readout(k==0?col.Top!:col.Bottom!,x+28,x+94,y,45);
            }
        }
    }
}
