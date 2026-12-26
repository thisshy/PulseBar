using System.Drawing.Drawing2D;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI;

internal sealed class Motion : IDisposable
{
    private readonly Action _paint;
    private System.Windows.Forms.Timer? _timer;
    private long _start;
    private int _duration;
    internal float Progress { get; private set; }=1;
    internal bool Running => Progress<1;
    internal static bool Allowed => Effects && !SystemInformation.HighContrast &&
        SystemInformation.IsMenuAnimationEnabled && !SystemInformation.TerminalServerSession;
    internal static bool Effects { get; set; }=true;
    internal float Ease => 1-MathF.Pow(1-Progress,3);

    internal Motion(Action paint) => _paint=paint;
    internal void Start(int ms)
    {
        if (!Allowed) { Stop(); _paint(); return; }
        if (_timer==null)
        {
            _timer=new() { Interval=16 };
            _timer.Tick+=Frame;
        }
        _duration=ms;
        _start=Environment.TickCount64;
        Progress=0;
        _timer.Start();
        _paint();
    }

    private void Frame(object? sender,EventArgs e)
    {
        Progress=Math.Clamp((Environment.TickCount64-_start)/(float)_duration,0,1);
        if (!Running) _timer?.Stop();
        _paint();
    }

    internal void Stop() { _timer?.Stop(); Progress=1; }
    public void Dispose() { Stop(); _timer?.Dispose(); _timer=null; }

    // A moving highlight travels around a single control and vanishes at rest.
    internal static void Shine(Graphics g,RectangleF bounds,float radius,float t,Color color)
    {
        if (t<=0 || t>=1) return;
        float x=bounds.X+(bounds.Width+72)*t-36;
        using var grad=new LinearGradientBrush(new PointF(x-38,0),new PointF(x+38,0),Color.Transparent,color);
        grad.InterpolationColors=new ColorBlend {
            Positions=[0,.5f,1],Colors=[Color.FromArgb(0,color),color,Color.FromArgb(0,color)] };
        using var pen=new Pen(grad,1.65f);
        using var path=Round(bounds.X,bounds.Y,bounds.Width,bounds.Height,radius);
        var state=g.Save();
        g.SetClip(new RectangleF(x-37,bounds.Y-2,74,bounds.Height+4),CombineMode.Intersect);
        g.DrawPath(pen,path);
        g.Restore(state);
    }

    internal static void Tab(Graphics g,float x,float travel)
    {
        // Stretch in the direction of travel and merge through a narrow waist.
        float left=x-travel, right=x+68+travel, mid=x+34;
        float pinch=travel*.24f;
        using var path=new GraphicsPath();
        path.AddArc(left,3,22,28,90,180);
        path.AddBezier(left+11,3,mid-10,3,mid-10,3+pinch,mid,3+pinch);
        path.AddBezier(mid,3+pinch,mid+10,3+pinch,mid+10,3,right-11,3);
        path.AddArc(right-22,3,22,28,270,180);
        path.AddBezier(right-11,31,mid+10,31,mid+10,31-pinch,mid,31-pinch);
        path.AddBezier(mid,31-pinch,mid-10,31-pinch,mid-10,31,left+11,31);
        path.CloseFigure();
        using var paint=new LinearGradientBrush(new PointF(left,0),new PointF(right,0),Selected,Mix(Selected,Lilac,.11f));
        g.FillPath(paint,path);
    }

    internal static void Reveal(Graphics g,Size size,float t,bool fromBottom)
    {
        float p=1-MathF.Pow(1-t,3);
        float w=32+(size.Width-32)*p,h=14+(size.Height-14)*p;
        using var mask=Round((size.Width-w)/2,fromBottom?size.Height-h:(size.Height-h)/2,w,h,Math.Max(.1f,Math.Min(h/2,26*(1-t))));
        g.SetClip(mask,CombineMode.Intersect);
    }
}
