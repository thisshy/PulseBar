using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace LiteMonitor.src.UI;

internal static class PanelArt
{
    internal static bool Light { get; set; }
    internal static Color Surface => Light ? Color.FromArgb(242, 246, 252) : Color.FromArgb(16, 23, 37);
    internal static Color Edge => Light ? Color.FromArgb(196, 210, 228) : Color.FromArgb(47, 64, 86);
    internal static Color Title => Light ? Color.FromArgb(19, 35, 58) : Color.FromArgb(243, 246, 255);
    internal static Color Muted => Light ? Color.FromArgb(74, 92, 119) : Color.FromArgb(164, 183, 207);
    internal static Color Ice => Light ? Color.FromArgb(0, 104, 158) : Color.FromArgb(111, 216, 254);
    internal static Color Lilac => Light ? Color.FromArgb(105, 65, 180) : Color.FromArgb(195, 165, 255);
    internal static Color Mint => Light ? Color.FromArgb(0, 125, 105) : Color.FromArgb(111, 226, 195);
    internal static Color Amber => Light ? Color.FromArgb(156, 88, 8) : Color.FromArgb(255, 204, 135);
    internal static Color Sheet => Light ? Color.FromArgb(255, 255, 255) : Color.FromArgb(24, 34, 51);
    internal static Color Raised => Light ? Color.FromArgb(227, 235, 246) : Color.FromArgb(33, 46, 67);
    internal static Color Selected => Light ? Color.FromArgb(211, 235, 250) : Color.FromArgb(36, 67, 94);
    internal static Color SoftLine => Light ? Color.FromArgb(209, 222, 237) : Color.FromArgb(36, 50, 70);
    internal static Color Coral => Light ? Color.FromArgb(192, 54, 68) : Color.FromArgb(255, 142, 150);

    internal static Color Mix(Color from, Color to, float t)
    {
        int Lerp(int a,int b) => (int)MathF.Round(a+(b-a)*t);
        return Color.FromArgb(Lerp(from.A,to.A),Lerp(from.R,to.R),Lerp(from.G,to.G),Lerp(from.B,to.B));
    }

    // Pixel-aligned vector mark so the caption is sharp at fractional DPI.
    internal static void Brand(Graphics g, float x, float y, float size)
    {
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(size/32,size/32);
        Box(g,new(.5f,.5f,31,31),8,Raised,Edge);
        using var grad=new LinearGradientBrush(new Point(4,16),new Point(28,16),Mint,Lilac);
        using var arc=new Pen(grad,2.6f){StartCap=LineCap.Round,EndCap=LineCap.Round};
        using var pulse=new Pen(Title,2.1f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        g.DrawArc(arc,5.5f,5.5f,21,21,159,222);
        g.DrawLines(pulse,new PointF[]{new(5,23),new(10.5f,23),new(14.3f,12.5f),new(18.5f,25.3f),new(21.3f,19),new(23,23),new(27,23)});
        g.Restore(state);
    }

    internal static Color Accent(string key) => key switch
    {
        _ when key.StartsWith("CPU") => Ice,
        _ when key.StartsWith("GPU") => Lilac,
        _ when key.StartsWith("NET") || key.StartsWith("DATA") => Amber,
        _ when key.StartsWith("BAT") => Light ? Color.FromArgb(82,113,21) : Color.FromArgb(193,229,137),
        _ when key.StartsWith("DASH") => Light ? Color.FromArgb(68,95,161) : Color.FromArgb(158,185,240),
        _ => Mint
    };

    internal static void Prepare(Graphics g, Size size, int w, int h)
    {
        g.ScaleTransform(size.Width / (float)w, size.Height / (float)h);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    internal static GraphicsPath Round(float x, float y, float w, float h, float r)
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
            case "moon":
                g.DrawBezier(pen,1,-8,-12,-7,-8,12,4,7);
                g.DrawLine(pen,4,7,8,3);
                g.DrawBezier(pen,8,3,1,4,-3,-3,1,-8);
                break;
            case "effects":
                g.DrawBezier(pen,-9,3,-4,3,-3,5,-2,9);
                g.DrawBezier(pen,-2,9,0,4,1,3,6,3);
                g.DrawBezier(pen,6,3,0,2,0,1,-2,-5);
                g.DrawBezier(pen,-2,-5,-3,1,-5,3,-9,3);
                g.DrawLine(pen,3,-6,9,-6);g.DrawLine(pen,6,-9,6,-3);
                break;
            case "sun":
                g.DrawEllipse(pen,-4,-4,8,8);
                for(int i=0;i<8;i++) { g.DrawLine(pen,0,-7,0,-9);g.RotateTransform(45); }
                break;
            case "search":
                g.DrawEllipse(pen,-8,-8,13,13);g.DrawLine(pen,3,3,9,9);
                break;
            case "align":
                g.DrawLine(pen,-8,-8,-8,8);
                g.DrawLine(pen,-4,-5,7,-5);g.DrawLine(pen,-4,0,3,0);g.DrawLine(pen,-4,5,7,5);
                break;
            case "refresh":
                g.DrawArc(pen,-7,-7,14,14,210,270);
                g.DrawLines(pen,new Point[]{new(-7,-8),new(-7,-3),new(-2,-3)});
                break;
            case "scale":
                g.DrawRectangle(pen,-8,-6,16,12);
                g.DrawLine(pen,-4,3,4,-3);g.DrawLine(pen,4,-3,4,1);g.DrawLine(pen,4,-3,0,-3);
                break;
            case "dial":
                g.DrawRectangle(pen,-8,-6,16,12);g.DrawLine(pen,0,-6,0,6);g.DrawLine(pen,-8,0,8,0);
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
