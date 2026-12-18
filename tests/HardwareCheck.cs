using LiteMonitor;
using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices;
using LiteMonitor.src.SystemServices.InfoService;
using LibreHardwareMonitor.Hardware;
using System.Diagnostics;
using System.Net;
using System.Text.Json;

// Run the checks executable from a dedicated local folder with copies of the
// machine's settings and traffic counters. No network addresses go into reports.
internal static class HardwareCheck
{
    internal static void Run()
    {
        string root=AppContext.BaseDirectory;
        if (!File.Exists(Path.Combine(root,"settings.json")) || File.Exists(Path.Combine(root,"PulseBar.exe")) ||
            !File.Exists(Path.Combine(root,"resources","LiteMonitorFPS.exe")))
            throw new InvalidOperationException("Run the probe in a separate folder with settings and the bundled FPS helper.");
        if (!FpsCounter.IsAdministrator() || Process.GetProcessesByName("LiteMonitorFPS").Length>0)
            throw new InvalidOperationException("Needs an elevated session and an idle FPS helper.");

        Settings.GlobalBlockSave=true;
        var cfg=Settings.Load();
        string[] preview=cfg.HoverKeys;
        cfg.ShowTaskbar=cfg.TaskbarHoverShowAll=true;
        cfg.HoverKeys=MetricCatalog.All;
        LanguageManager.Load(cfg.Language);
        TrafficLogger.Load();
        var samples=MetricCatalog.All.ToDictionary(k=>k,_=>new List<float?>());
        var failures=new Dictionary<string,string>();
        int fpsLive=0,estimated=0;
        var info=InfoService.Instance;
        using var mon=new HardwareMonitor(cfg);
        Thread.Sleep(2000);
        lock(mon.SyncLock) { if (!mon.ComputerInstance.Hardware.Any()) throw new Exception("Hardware initialization failed"); }
        const int n=16;
        for (int i=-5;i<n;i++)
        {
            var timer=Stopwatch.StartNew();
            mon.UpdateAll();
            info.Update();
            foreach (string k in MetricCatalog.All)
            {
                float? v=null;
                try
                {
                    if (k.StartsWith("DASH."))
                    {
                        string s=info.GetValue(k[5..]);
                        bool valid=k switch {
                            "DASH.IP" => IPAddress.TryParse(s,out var ip) && !IPAddress.IsLoopback(ip) && !ip.Equals(IPAddress.Any),
                            "DASH.HOST" => s==Environment.MachineName,
                            "DASH.Time" => s.Contains(':'),
                            _ => s.Any(char.IsDigit)
                        };
                        if (valid) v=1;
                    }
                    else v=mon.Get(k);
                }
                catch (Exception e) { failures[k]=e.GetType().Name; }
                if (i>=0) samples[k].Add(v is float f && float.IsFinite(f)?f:null);
            }
            if (i>=0)
            {
                if (Process.GetProcessesByName("LiteMonitorFPS").Length>0) fpsLive++;
                if (Radeon780M.PowerEstimated) estimated++;
            }
            Thread.Sleep(Math.Max(5,1000-(int)timer.ElapsedMilliseconds));
        }
        var raw=new List<string>();
        void Visit(IHardware hw)
        {
            foreach (var s in hw.Sensors)
            {
                if (s.SensorType is SensorType.Fan or SensorType.Voltage or SensorType.Temperature or
                    SensorType.Current or SensorType.Power || hw.HardwareType==HardwareType.Battery ||
                    (hw.HardwareType==HardwareType.GpuAmd && s.SensorType is SensorType.SmallData or SensorType.Load))
                    raw.Add($"{hw.HardwareType} {s.SensorType} {s.Name}={s.Value:0.###}");
            }
            foreach (var sub in hw.SubHardware) Visit(sub);
        }
        lock(mon.SyncLock) foreach (var h in mon.ComputerInstance.Hardware) Visit(h);
        var rows=samples.Select(entry=>{
            string key=entry.Key;
            var a=entry.Value.Where(v=>v.HasValue).Select(v=>v!.Value).ToArray();
            float? mean=a.Length>0?a.Average():null;
            string display=mean==null?"—":key.StartsWith("DASH.")?"OK":
                MetricUtils.GetValueStr(key,mean)+MetricUtils.GetUnitStr(key,mean,MetricUtils.UnitContext.Panel);
            return new {key,count=a.Length,positive=a.Count(v=>v>0),min=entry.Value.Min(),max=entry.Value.Max(),mean,display,
                distinct=a.Distinct().Count()};
        }).ToArray();
        var sources=new[]{"CPU.Fan","GPU.Fan","CASE.Fan","CPU.Voltage","MOBO.Temp","GPU.Clock"}.ToDictionary(k=>k,mon.SensorName);
        var report=new {time=DateTimeOffset.Now, n, fpsLive, estimated, rows, raw, sources, failures};
        var data=preview.Where(k=>k!="DASH.IP" && k!="DASH.HOST").Select(k=>new MetricItem
        {
            Key=k,Value=samples[k].Last(),TextValue=k.StartsWith("DASH.") ? info.GetValue(k[5..]) : ""
        }).ToArray();
        if (data.Length>0)
        {
            var size=LiteMonitor.src.UI.Helpers.LiteTooltipForm.DesignSize(data);
            using var bmp=new Bitmap(size.Width*2,size.Height*2);
            using var g=Graphics.FromImage(bmp);
            LiteMonitor.src.UI.Helpers.LiteTooltipForm.Draw(g,bmp.Size,cfg,data);
            bmp.Save(Path.Combine(root,"preview.png"),System.Drawing.Imaging.ImageFormat.Png);
        }
        File.WriteAllText(Path.Combine(root,"readings.json"),JsonSerializer.Serialize(report));
        Console.WriteLine($"Completed {rows.Length} metrics, {n} samples each.");
    }
}
