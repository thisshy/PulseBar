using System.Diagnostics;
using LiteMonitor;
using LiteMonitor.src.Core;
using LiteMonitor.src.UI;
class InteractionCheck
{
    internal static void Run()
    {
        static void Bench(string label,int count,Action<int> test)
        {
            for(int i=0;i<8;i++) test(i);
            var timer=Stopwatch.StartNew();
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<count;i++) test(i);
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            Console.WriteLine($"{label}: {count} ops, {timer.Elapsed.TotalMilliseconds/count:F3} ms/op, {bytes/count} B/op");
        }
        var cfg=Settings.Load(); cfg.Language="zh"; LanguageManager.Load("zh");
        using var settings=new SettingsForm(cfg,null,null!);
        _=settings.Handle;
        settings.Fit(96,new Rectangle(0,0,1920,1080));
        foreach(Control c in settings.Controls) _=c.Handle;
        settings.ShowInTaskbar=false;settings.Opacity=0;settings.Show();Application.DoEvents();
        var filter=settings.Controls.OfType<TextBox>().Single();
        Bench("search",38,i=>filter.Text=i%2==0?"GPU":"");
        Bench("tabs",28,i=>settings.SwitchPage(i%2==0?"Hover":"Taskbar"));
        using var chart=new Probe { Size=new Size(1160,460) };
        _=chart.Handle;
        chart.SetSeries(Enumerable.Range(0,4).Select(j=>new TrendChartSeries {
            Key=$"key{j}",Label=$"Series {j}",Unit="W",Color=Color.Cyan,
            Points=Enumerable.Range(0,288).Select(i=>new TrendChartPoint {
                Time=DateTime.Today.AddMinutes(i*5),Avg=30+j*5+6*(float)Math.Sin(i*.2),Max=55,Min=18,Count=5
            }).ToList()
        }));
        using var b=new Bitmap(chart.Width,chart.Height);
        using var g=Graphics.FromImage(b);
        chart.Frame(g);
        Bench("pointer",600,i=>chart.Track(148+i%800));
        Bench("chart",100,i=>{ chart.Track(148+i*7);chart.Frame(g); });
    }
    private sealed class Probe:TrendChartControl
    {
        internal void Track(int x)=>OnMouseMove(new MouseEventArgs(MouseButtons.None,0,x,210,0));
        internal void Frame(Graphics g){using var ev=new PaintEventArgs(g,ClientRectangle);OnPaint(ev);}
    }
}
