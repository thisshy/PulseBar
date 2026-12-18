using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace LiteMonitor.src.UI;

internal static class PanelArt
{
    internal static readonly Color Surface = Color.FromArgb(21, 27, 41);
    internal static readonly Color Edge = Color.FromArgb(52, 65, 88);
    internal static readonly Color Title = Color.FromArgb(243, 246, 255);
    internal static readonly Color Muted = Color.FromArgb(173, 188, 210);
    internal static readonly Color Ice = Color.FromArgb(118, 218, 255);
    internal static readonly Color Lilac = Color.FromArgb(195, 165, 255);
    internal static readonly Color Mint = Color.FromArgb(111, 226, 195);
    internal static readonly Color Amber = Color.FromArgb(255, 204, 135);
    internal static Color Accent(string key) => key switch
    {
        _ when key.StartsWith("CPU") => Ice,
        _ when key.StartsWith("GPU") => Lilac,
        _ when key.StartsWith("NET") || key.StartsWith("DATA") => Amber,
        _ when key.StartsWith("BAT") => Color.FromArgb(193,229,137),
        _ when key.StartsWith("DASH") => Color.FromArgb(158,185,240),
        _ => Mint
    };

    internal static void Prepare(Graphics g, Size size, int w, int h)
    {
        g.ScaleTransform(size.Width / (float)w, size.Height / (float)h);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    private static GraphicsPath Round(float x, float y, float w, float h, float r)
    {
        var path = new GraphicsPath();
        float d = Math.Min(Math.Min(w,h),2*r);
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x+w-d, y, d, d, 270, 90);
        path.AddArc(x+w-d, y+h-d, d, d, 0, 90);
        path.AddArc(x, y+h-d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static void Corners(Form form, float radius)
    {
        using var path = Round(0,0,form.Width,form.Height,radius);
        form.Region = new Region(path);
    }

    internal static void Box(Graphics g, RectangleF r, float radius, Color fill, Color? line = null)
    {
        using var path = Round(r.X, r.Y, r.Width, r.Height, radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (line is Color color)
        {
            using var p = new Pen(color);
            g.DrawPath(p, path);
        }
    }

    internal static void Label(Graphics g, string text, float x, float centerY, float width, float px,
        Color color, bool bold = false, StringAlignment align = StringAlignment.Near, bool numeric = false)
    {
        using var font = new Font(numeric ? "Segoe UI" : "Microsoft YaHei UI", px,
            bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = (StringFormat)StringFormat.GenericTypographic.Clone();
        format.FormatFlags |= StringFormatFlags.NoWrap;
        format.Alignment = align;
        format.LineAlignment = StringAlignment.Center;
        format.Trimming = StringTrimming.EllipsisCharacter;
        g.DrawString(text, font, brush, new RectangleF(x, centerY-18, width, 36), format);
    }

    internal static void Symbol(Graphics g, string key, int x, int y, Color color)
    {
        using var pen = new Pen(color, 1.55f) { StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round };
        var state = g.Save();
        g.TranslateTransform(x,y);
        switch (key)
        {
            case "CPU.Fan": case "GPU.Fan": case "CASE.Fan":
                g.DrawEllipse(pen,-2,-2,4,4);
                for (int i=0;i<4;i++)
                {
                    g.DrawBezier(pen,0,-2,-4,-9,7,-10,4,-6);
                    g.DrawLine(pen,4,-6,2,-1);
                    g.RotateTransform(90);
                }
                break;
            case "CPU.Pump":
                g.DrawBezier(pen,0,-9,-21,14,21,14,0,-9);
                g.DrawArc(pen,-3,-2,6,6,75,90);
                break;
            case "BAT.Percent": case "BAT.Power": case "BAT.Current": case "BAT.Voltage":
                g.DrawRectangle(pen,-9,-5,16,10);
                g.DrawLine(pen,9,-2,9,2);
                for (int i=-6;i<=0;i+=3) g.DrawLine(pen,i,-2,i,2);
                break;
            case "DASH.HOST": case "FPS":
                g.DrawRectangle(pen,-8,-6,16,11);
                g.DrawLine(pen,0,6,0,8);
                g.DrawLine(pen,-4,8,4,8);
                if (key=="FPS") g.DrawLines(pen,new Point[]{new(-5,1),new(-2,-2),new(1,1),new(4,-2)});
                break;
            case "DASH.IP":
                g.DrawEllipse(pen,-8,-8,16,16);
                g.DrawEllipse(pen,-4,-8,8,16);
                g.DrawLine(pen,-8,0,8,0);
                break;
            case "CPU.Clock": case "GPU.Clock": case "CPU.Load":
                g.DrawArc(pen,-8,-6,16,16,145,250);
                g.DrawLine(pen,0,2,4,-3);
                g.DrawEllipse(pen,-1,1,2,2);
                break;
            case "DASH.Uptime": case "DASH.Time":
            case "time":
                g.DrawEllipse(pen,-8,-8,16,16);
                g.DrawLines(pen,new Point[] {new(0,-5),new(0,0),new(3,2)});
                break;
            case "start":
                g.DrawArc(pen,-7,-7,14,14,-50,280);
                g.DrawLine(pen,0,-9,0,0);
                break;
            case "close":
                g.DrawLine(pen,-5,-5,5,5);
                g.DrawLine(pen,-5,5,5,-5);
                break;
            case "eye":
                g.DrawBezier(pen,-9,0,-4,-9,4,-9,9,0);
                g.DrawBezier(pen,-9,0,-4,9,4,9,9,0);
                g.DrawEllipse(pen,-2,-2,4,4);
                break;
            case "GPU.Load": case "gpu":
                g.DrawRectangle(pen,-8,-5,16,10);
                g.DrawEllipse(pen,-6,-3,6,6);
                for (int i=-2;i<=2;i+=2) g.DrawLine(pen,3,i,6,i);
                g.DrawLine(pen,-4,7,4,7);
                break;
            case "CPU.Power": case "GPU.Power": case "CPU.Voltage":
                g.DrawPolygon(pen,new Point[]{new(2,-9),new(-6,1),new(0,1),new(-2,9),new(6,-1),new(0,-1)});
                break;
            case "CPU.Temp": case "GPU.Temp": case "MOBO.Temp":
                g.DrawArc(pen,-2,-8,4,4,180,180);
                g.DrawLine(pen,-2,-6,-2,1); g.DrawLine(pen,2,-6,2,1);
                g.DrawArc(pen,-4,0,8,8,-60,300);
                g.DrawLine(pen,0,-1,0,5);
                break;
            case "MEM.Load": case "GPU.VRAM":
                g.DrawRectangle(pen,-8,-5,16,9);
                for (int i=-5;i<=5;i+=5) {g.DrawLine(pen,i,-2,i,1);g.DrawLine(pen,i,4,i,6);}
                break;
            case "NET.Up": case "NET.Down": case "DATA.DayUp": case "DATA.DayDown":
                int k = key.EndsWith("Up") ? -1 : 1;
                g.DrawLine(pen,0,-7,0,7);
                g.DrawLines(pen,new Point[]{new(-6,k),new(0,7*k),new(6,k)});
                break;
            case "DISK.Temp": case "DISK.Read": case "DISK.Write":
                g.DrawPolygon(pen,new Point[]{new(-8,2),new(-5,-5),new(5,-5),new(8,2),new(8,6),new(-8,6)});
                g.DrawLine(pen,-8,2,8,2); g.DrawLine(pen,-5,4,-4,4);
                break;
            default:
                g.DrawLines(pen,new Point[]{new(-9,1),new(-5,1),new(-2,-6),new(2,6),new(5,-1),new(9,-1)});
                break;
        }
        g.Restore(state);
    }
}
