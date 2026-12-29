using System.Drawing.Imaging;
using System.Reflection;
using LiteMonitor;
using LiteMonitor.src.Core;
using LiteMonitor.src.UI;
using LiteMonitor.src.UI.Helpers;

internal static class InterfaceCheck
{
    internal static void Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var cfg=Settings.Load().DeepClone();
        Settings.DetectedRamTotalGB=32;
        Settings.DetectedGpuVramTotalGB=8;
        static float? Example(string key) => key switch
        {
            "CPU.Temp"=>54.3f, "CPU.Power"=>18.1f, "CPU.Load"=>22.1f, "CPU.Clock"=>2900,
            "GPU.Load"=>12.4f, "GPU.Power"=>9.2f, "GPU.Temp"=>46, "GPU.VRAM"=>32,
            "MEM.Load"=>58.44f, "DISK.Temp"=>33, "NET.Up"=>21.8f*1024, "NET.Down"=>4.84f*1048576,
            "CPU.Fan"=>0, "CASE.Fan"=>2240, _=>null
        };
        var random=new Random(42);
        static void Expect(bool ok,string detail){if(!ok)throw new InvalidOperationException(detail);}
        static void Press(Control parent,string name)
        {
            var btn=parent.Controls.Cast<Control>().Single(c=>c.AccessibleName==name);
            typeof(Control).GetMethod("OnClick",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(btn,[EventArgs.Empty]);
        }

        static void Handles(Control c)
        {
            _=c.Handle;
            foreach(Control child in c.Controls) Handles(child);
        }
        void Snap(Control window,string name)
        {
            Handles(window);
            window.PerformLayout();
            using var image=new Bitmap(window.Width,window.Height);
            window.DrawToBitmap(image,window.ClientRectangle);
            image.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        }

        var now=DateTime.Now;
        var history=(HardwareHistoryData)typeof(HardwareHistoryLogger).GetProperty("Data",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
        for(int i=0;i<60;i++)
        {
            if (i is >=12 and <25) continue; // suspend / resume
            var sample=new HardwareHistoryPoint{Time=now.AddMinutes(i-59),Values=new MinuteValues(3)};
            int j=0;
            foreach(var key in new[]{"CPU.Temp","GPU.Temp","DISK.Temp"})
            {
                float val=64-14*j+(float)(4*Math.Sin(i*.29-j)+6*Math.Cos(i*.18+j)+random.NextDouble()*3);
                sample.Values.Add(key,new HardwareHistoryValue{Count=6,Avg=val,Min=val-2,Max=val+4});
                j++;
            }
            history.Points.Add(sample);
        }
        for(int n=0;n<34;n++)
            TrafficLogger.Data.History[now.AddDays(-n).ToString("yyyy-MM-dd")]=new DailyRecord {
                Upload=random.NextInt64(2000000,1200000000),Download=random.NextInt64(80000000,7300000000) };
        cfg.SessionUploadBytes=206312004; cfg.SessionDownloadBytes=2023456789;
        foreach(string lang in new[]{"zh","en"})
        {
            cfg.Language=lang;
            LanguageManager.Load(lang);
            bool zh=lang=="zh";
            using var settings=new SettingsForm(cfg,null,null!){ ReadCached=Example };
            Handles(settings);
            settings.Fit(144,new Rectangle(0,0,2560,1440));
            var field=settings.Controls.OfType<TextBox>().Single();
            field.Text="GPU.";
            settings.SwitchPage("Hover");
            Expect(field.Text.Length==0,"Popup search independent");
            settings.SwitchPage("Taskbar");
            Expect(field.Text=="GPU." && !field.IsDisposed,"Taskbar search restored");
            field.Clear();
            foreach(string theme in new[]{"dark","light"})
            {
                string path=lang+"-"+theme+"-";
                if (theme=="light") Press(settings,zh?"切换主题":"Switch theme");
                Expect(PanelArt.Light==(theme=="light"),"Theme preview");
                settings.SwitchPage("Taskbar");
                Snap(settings,path+"settings");
                Press(settings,"GPU");
                Snap(settings,path+"filter");
                Press(settings,zh?"全部":"All");
                settings.SwitchPage("Hover");
                Snap(settings,path+"picker");
                settings.SwitchPage("Order"); Snap(settings,path+"order");
                var allConfig=cfg.DeepClone();
                allConfig.LightAppearance=PanelArt.Light;
                using (var full=new SettingsForm(allConfig,null,null!){ ReadCached=Example })
                {
                    Handles(full);
                    full.Fit(144,new Rectangle(0,0,2560,1440));
                    Press(full,zh?"全选":"Select all");
                    full.SwitchPage("Order");
                    Snap(full,path+"all");
                    Press(full,zh?"预览":"Preview");
                    Snap(full,path+"preview");
                }
                Expect(PanelArt.Light==(theme=="light"),"Theme after preview");
                settings.SwitchPage("Sensors"); Snap(settings,path+"sensors");
                Press(settings,zh?"风扇与温度":"Fans & temps"); Snap(settings,path+"fans");
                Press(settings,zh?"主要设备":"Devices");
                settings.SwitchPage("Appearance"); Snap(settings,path+"general");
                for (int i=0;i<10;i++) Press(settings,zh?"增大任务栏字号":"Increase taskbar text size");
                Snap(settings,path+"large-text");
                Press(settings,zh?"还原任务栏字号":"Reset taskbar text size");
                Press(settings,zh?"界面动效":"Interface motion");
                Expect(!Motion.Effects,"Reduced motion");
                Press(settings,zh?"界面动效":"Interface motion");
                settings.SwitchPage("Taskbar");
                using (var trend=new HardwareTrendForm(cfg){FormBorderStyle=FormBorderStyle.None})
                {
                    Snap(trend,path+"trend");
                    var chart=trend.Controls.OfType<TrendChartControl>().Single();
                    Expect(chart.Width>0 && chart.Height>80,"History viewport");
                    var tip=typeof(TrendChartControl).GetMethod("OnMouseMove",BindingFlags.NonPublic|BindingFlags.Instance)!;
                    tip.Invoke(chart,[new MouseEventArgs(MouseButtons.None,0,chart.Width/2,chart.Height/2,0)]);
                    Snap(trend,path+"chart");
                    foreach(var b in trend.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Button>()).Where(b=>b.Text!="导出 CSV" && b.Text!="Export CSV").ToArray())
                    {
                        typeof(Control).GetMethod("OnClick",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(b,[EventArgs.Empty]);
                    }
                    trend.Size=trend.MinimumSize;
                    Snap(trend,path+"empty");
                }
                using (var net=new TrafficHistoryForm(cfg){FormBorderStyle=FormBorderStyle.None})
                {
                    Snap(net,path+"traffic");
                    var grid=net.Controls.OfType<DataGridView>().Single();
                    Expect(grid.Rows.Count>=34,"Daily history");
                    grid.Sort(grid.Columns[1],System.ComponentModel.ListSortDirection.Descending);
                    foreach(var b in net.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Button>()).ToArray())
                        typeof(Control).GetMethod("OnClick",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(b,[EventArgs.Empty]);
                    Expect(grid.Rows.Count>0 && grid.Rows.Count<=2,"Annual history");
                }
                using(var install=new UpdateDialog(new DownloadContext{
                    Title=zh?"安装硬件监控驱动":"Install monitoring driver",
                    Description=zh?"读取温度和功耗需要 PawnIO 驱动。安装完成后，请按提示重新启动。":"Hardware sensors need the PawnIO driver. Restart when prompted.",
                    VersionLabel="PawnIO 2.2.0"},cfg){FormBorderStyle=FormBorderStyle.None})
                    Snap(install,path+"driver");
                var metrics=MetricCatalog.DefaultHover.Select((k,i)=>new MetricItem{
                    Key=k,TextValue=i==0 ? zh?"1 天 3 时 9 分":"1d 3h 9m":"",
                    Value=new float[]{0,9.53f,54.3f,2900,18.1f,12.4f,58.44f,33,21.8f*1024,4.84f*1048576}[i]
                }).ToArray();
                Settings.DetectedRamTotalGB=32;
                Size sz=LiteTooltipForm.DesignSize(metrics);
                using var popup=new Bitmap(3*sz.Width,3*sz.Height);
                using(var g=Graphics.FromImage(popup)) LiteTooltipForm.Draw(g,popup.Size,cfg,metrics);
                popup.Save(Path.Combine(folder,path+"popup.png"),ImageFormat.Png);
                var keys=cfg.MonitorItems.Where(c=>c.VisibleInTaskbar).OrderBy(c=>c.TaskbarSortIndex);
                float[] v=[54.3f,18.1f,12.4f,9.22f,58.44f,33,21.8f*1024,4.84f*1048576];
                var pairs=keys.Select((k,i)=>new MetricItem{Key=k.Key,Value=v[i],BoundConfig=k})
                    .Chunk(2).Select(p=>new Column{Top=p[0],Bottom=p[1]}).ToList();
                using var bar=new Bitmap(DialStrip.Layout(pairs,240),240);
                using(var g=Graphics.FromImage(bar)) DialStrip.Paint(g,pairs,bar.Size);
                bar.Save(Path.Combine(folder,path+"bar.png"),ImageFormat.Png);
            }
            Press(settings,zh?"切换主题":"Switch theme");
            Expect(!PanelArt.Light,"Back to original theme");
        }
        cfg.Language="zh";
        LanguageManager.Load(cfg.Language);
        RunMotion(cfg,folder);
        Console.WriteLine("PASS: both languages, both themes, settings, driver prompt, chart, traffic and popup");
    }
    private static void RunMotion(Settings cfg,string folder)
    {
        using var form=new SettingsForm(cfg,null,null!) {ShowInTaskbar=false,Opacity=0};
        void Click(string caption)
        {
            var b=form.Controls.Cast<Control>().Single(x=>x.AccessibleName==caption);
            typeof(Control).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(b,[EventArgs.Empty]);
        }
        static void Advance(int ms)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            do { Application.DoEvents(); Thread.Sleep(5); } while(clock.ElapsedMilliseconds<ms);
        }
        form.Show();
        form.Fit(96,new Rectangle(0,0,1920,1080));
        Advance(30);
        for(int i=0;i<3;i++)
        {
            Click("切换主题");
            Advance(30);
            Click("浮窗"); Click("切换主题"); Click("任务栏");
            var search=form.Controls.OfType<TextBox>().Single();
            search.Text="no-such-metric";
            Click("清除筛选");
            Click("CPU 温度"); Advance(35);Click("CPU 温度");
            Click("传感器"); Click("常规"); Click("排列");Click("任务栏");
            if(form.Controls.Cast<Control>().Count(c=>MetricCatalog.All.Contains(c.AccessibleDescription))!=32)
                throw new Exception("Missing metrics after navigation");
        }
        Click("切换主题");
        foreach (var layer in form.Controls.Cast<Control>().Where(c=>c.GetType().Name=="Mirror"))
        {
            // Verify the control keeps a valid clipping region for its whole lifetime.
            using var clip=layer.Region!.Clone();
        }
        Advance(390);
        if(!PanelArt.Light || form.Controls.Cast<Control>().Any(x=>x.GetType().Name=="Mirror"))
            throw new Exception("Mirror did not settle");
        Click("切换主题"); Advance(390);
        if(PanelArt.Light) throw new Exception("Dark mode did not return");
        Click("常规"); Click("界面动效");
        Click("切换主题");
        if(Motion.Allowed || form.Controls.Cast<Control>().Any(x=>x.GetType().Name=="Mirror"))
            throw new Exception("Animation while motion was off");
        Click("取消");
        if(PanelArt.Light || !Motion.Effects) throw new Exception("Cancelled changes persisted");
        Console.WriteLine($"PASS: rapid interruption, theme rollback and reduced motion, system animation={Motion.Allowed}");
    }
}
