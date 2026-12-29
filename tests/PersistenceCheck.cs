using System.Reflection;
using System.Text.Json;
using LiteMonitor;
using LiteMonitor.src.Core;
using LiteMonitor.src.UI;
using LiteMonitor.src.UI.Helpers;

internal static class PersistenceCheck
{
    internal static void Run()
    {
        string dir=AppContext.BaseDirectory;
        if (!File.Exists(Path.Combine(dir,"isolated-test.flag")) || File.Exists(Path.Combine(dir,"PulseBar.exe")))
            throw new InvalidOperationException("Use an isolated test folder, never a live installation.");
        string history=Path.Combine(dir,"HardwareHistory.json");
        var cfg=Settings.Load();
        cfg.Language="zh";
        LanguageManager.Load(cfg.Language);

        // Exercise the real save handlers with a hidden form and disposable configuration.
        using (var form=new SettingsForm(cfg,null,null!))
        {
            _=form.Handle;
            form.SwitchPage("Hover");
            var search=form.Controls.OfType<TextBox>().Single();
            search.Text="风扇";
            var original=cfg.HoverKeys.ToArray();
            Control Button(string name) => form.Controls.Cast<Control>().Single(c=>c.AccessibleName==name);
            void Click(Control item) => typeof(Control).GetMethod("OnClick",BindingFlags.NonPublic|BindingFlags.Instance)!
                .Invoke(item,[EventArgs.Empty]);
            var metric=form.Controls.Cast<Control>().First(x=>x.AccessibleDescription=="GPU.Fan");
            Click(metric);
            Click(Button("保存"));
            CheckPage();
            if (SettingsHelper.Load().HoverKeys.Contains("GPU.Fan")==original.Contains("GPU.Fan"))
                throw new Exception("Button did not persist an edit");
            Click(metric);
            typeof(SettingsForm).GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic)!
                .Invoke(form,[new Message(),Keys.Control|Keys.S]);
            CheckPage();
            var saved=SettingsHelper.Load();
            if (saved.HoverKeys.Contains("GPU.Fan")!=original.Contains("GPU.Fan"))
                throw new Exception("Ctrl+S did not persist the second edit");
            form.SwitchPage("Appearance");
            var increase=Button("增大任务栏字号");
            for (int i=0;i<5;i++) Click(increase);
            if (cfg.TaskbarFontScalePercent!=100) throw new Exception("Draft changed live text size");
            Click(Button("保存"));
            if (increase.IsDisposed || SettingsHelper.Load().TaskbarFontScalePercent!=125 ||
                cfg.TaskbarFontScalePercent!=125 || cfg.HoverScalePercent!=saved.HoverScalePercent)
                throw new Exception("Taskbar text size was not saved independently");
            Click(Button("还原任务栏字号"));
            Click(Button("保存"));
            if (SettingsHelper.Load().TaskbarFontScalePercent!=100) throw new Exception("Reset did not persist");
            Click(Button("减小任务栏字号"));
            form.SwitchPage("Hover");
            Click(form.Controls.Cast<Control>().First(x=>x.AccessibleDescription=="GPU.Fan"));
            Click(Button("取消"));
            if (SettingsHelper.Load().TaskbarFontScalePercent!=100) throw new Exception("Cancel changed the taskbar font");
            if (!SettingsHelper.Load().HoverKeys.SequenceEqual(saved.HoverKeys))
                throw new Exception("Cancel changed the last saved state");
            void CheckPage()
            {
                if (form.IsDisposed || !form.IsHandleCreated || search.IsDisposed || search.Text!="风扇" ||
                    !form.Controls.Contains(metric) || form.DialogResult!=DialogResult.None)
                    throw new Exception("Settings lost the page, selection or filter");
            }
        }
        Console.WriteLine("PASS: save button, second edit, Ctrl+S, retained controls and cancel");
        using (var owner=new Form { ShowInTaskbar=false, Opacity=0 })
        {
            _=owner.Handle;
            var probeCfg=cfg.DeepClone();
            probeCfg.TaskbarClickThrough=false;
            probeCfg.TaskbarHoverShowAll=true;
            probeCfg.HoverKeys=["CPU.Temp"];
            var popups=new List<LiteTooltipForm>();
            using var helper=new TaskbarTooltipHelper(owner,probeCfg,
                ()=>[new MetricItem { Key="CPU.Temp",Value=48 }],()=>{
                    var popup=new LiteTooltipForm { Opacity=0 };
                    popups.Add(popup);
                    return popup;
                });
            void Fire(string name) => typeof(TaskbarTooltipHelper)
                .GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance)!
                .Invoke(helper,[owner,EventArgs.Empty]);
            if (popups.Count!=0) throw new Exception("Eager popup");
            for (int i=0;i<5;i++)
            {
                Fire("Enter");
                Fire("OnDelay");
                if (popups.Count!=i+1 || !popups[i].Visible) throw new Exception("Popup failed to reopen");
                popups[i].Close();
                Fire("Leave");
                if (!popups[i].IsDisposed) throw new Exception("Popup did not close");
            }
            helper.ReloadMode();
            Fire("Enter");
            Fire("OnDelay");
            probeCfg.TaskbarHoverShowAll=false;
            helper.ReloadMode();
            helper.UpdateContent();
            helper.Dispose();
            Fire("OnDelay");
            if (popups.Count!=6 || popups.Any(p=>!p.IsDisposed)) throw new Exception("Popup leaked");
        }
        Console.WriteLine("PASS: popup close / re-hover x5, reload, disable and late timer.");
        var initial=GC.GetTotalMemory(true);
        HardwareHistoryLogger.Load();
        var loaded=GC.GetTotalMemory(true);
        var start=GC.GetTotalAllocatedBytes(true);
        HardwareHistoryLogger.Save();
        long bytes=GC.GetTotalAllocatedBytes(true)-start;
        using var old=JsonDocument.Parse(File.ReadAllBytes(history+".bak"));
        using var latest=JsonDocument.Parse(File.ReadAllBytes(history));
        var points=old.RootElement.GetProperty("Points");
        var output=latest.RootElement.GetProperty("Points");
        int count=0, metrics=0;
        var cutoff=DateTime.Now.AddDays(-7);
        foreach (var original in points.EnumerateArray())
        {
            var date=original.GetProperty("Time").GetDateTime();
            if (date<cutoff.AddSeconds(-2)) continue;
            var now=output[count++];
            if (now.GetProperty("Time").GetDateTime()!=date) throw new Exception("Lost a history point");
            foreach (var m in original.GetProperty("Values").EnumerateObject())
            {
                var entry=now.GetProperty("Values").GetProperty(m.Name);
                foreach (var property in m.Value.EnumerateObject())
                    if (entry.GetProperty(property.Name).GetSingle()!=property.Value.GetSingle())
                        throw new Exception("Changed history data");
                metrics++;
            }
        }
        if (count==0 || count!=output.GetArrayLength() || count!=HardwareHistoryLogger.GetPoints(DateTime.MinValue).Count)
            throw new Exception("Unexpected history length");
        Console.WriteLine($"PASS: {count} minute rows, {metrics} metrics. Live heap delta {loaded-initial:N0} B, save allocated {bytes:N0} B.");
        File.WriteAllText(history,"{");
        HardwareHistoryLogger.Load();
        if (HardwareHistoryLogger.GetPoints(DateTime.MinValue).Count!=count) throw new Exception("Backup fallback");
        Console.WriteLine("PASS: backup recovery");
        ReleaseChecks.Run(count);
    }
}
