using LiteMonitor.src.Core;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI.Helpers;

internal sealed class LiteTooltipForm : Form
{
    private static readonly string[] Names = ["CPU 使用率","CPU 温度","CPU 频率","CPU 功耗","GPU 使用率","内存占用","磁盘温度","上传","下载"];
    private static readonly string[] English = ["CPU usage","CPU temp","CPU clock","CPU power","GPU usage","Memory","Disk temp","Upload","Download"];
    private const int H = 426;
    private float?[]? _data;
    private Settings? _cfg;

    public LiteTooltipForm()
    {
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

    internal void SetData(float?[] data, Settings cfg, int dpi, Rectangle target, Point cursor)
    {
        _data = data;
        _cfg = cfg;
        var area = Screen.FromRectangle(target).WorkingArea;
        const int w = 228;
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
        if (_cfg != null && _data != null) Draw(e.Graphics, ClientSize, _cfg, _data, Environment.TickCount64);
    }

    internal static void Draw(Graphics g, Size size, Settings cfg, float?[] data, long now)
    {
        const int w = 228;
        var saved = g.Save();
        Prepare(g,size,w,H);
        Color main = Color.FromArgb(240,246,245), secondary = Color.FromArgb(165,184,183);
        Color green = Color.FromArgb(89,234,197);
        Box(g,new(.5f,.5f,w-1,H-1),12,Color.FromArgb(22,29,30),Color.FromArgb(61,78,79));
        bool zh = cfg.Language.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        var time = TimeSpan.FromMilliseconds(now);
        Symbol(g,"time",27,28,green);
        Label(g,zh ? "已开机" : "Uptime",47,28,78,14,secondary);
        string uptime = zh ? $"{time.Days} 天 {time.Hours} 时 {time.Minutes} 分" : $"{time.Days}d {time.Hours}h {time.Minutes}m";
        Label(g,uptime,w-162,28,142,15,main,false,StringAlignment.Far);
        using var line = new Pen(Color.FromArgb(49,63,63));
        foreach (int y in new[]{56,217,337}) g.DrawLine(line,19,y,w-19,y);
        for (int i=0;i<Settings.HoverKeys.Length;i++)
        {
            int y=82+37*i+(i>=4 ? 9 : 0)+(i>=7 ? 9 : 0);
            var key = Settings.HoverKeys[i];
            var v = data[i] is float value && float.IsFinite(value) ? data[i] : null;
            bool warm = (i==1 && v>=60) || (i==6 && v>=50);
            Label(g,(zh ? Names : English)[i],19,y,90,15,Color.FromArgb(218,230,229));
            string number = v.HasValue ? MetricUtils.GetValueStr(key,v,false) : "—";
            string unit = v.HasValue ? MetricUtils.GetUnitStr(key,v,MetricUtils.UnitContext.Panel).Trim() : "";
            Label(g,number,w-116,y,56,18,warm ? Amber : i >= 7 ? Ice : main,true,StringAlignment.Far,true);
            Label(g,unit,w-53,y+1,47,13,secondary,true,StringAlignment.Near,true);
        }
        g.Restore(saved);
    }
}
