using System.Reflection;
using LiteMonitor;
using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices;
using LiteMonitor.src.UI;

internal static class ReleaseChecks
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private static Control Button(Control form, string name) =>
        form.Controls.Cast<Control>().Single(c => c.AccessibleName == name);

    private static void Click(Control form, string name)
    {
        var item = Button(form, name);
        if (item.Enabled) typeof(Control).GetMethod("OnClick", Instance)!.Invoke(item, [EventArgs.Empty]);
    }

    private static void Escape(SettingsForm form) =>
        typeof(SettingsForm).GetMethod("ProcessCmdKey", Instance)!.Invoke(form, [new Message(), Keys.Escape]);

    // Called from the isolated storage harness only.
    internal static void Run(int expectedRows)
    {
        CheckRecovery(expectedRows);
        CheckHoverOnly();
        CheckFilters();
        CheckPreview();
        CheckGaps();
        Check(FirmwareFans.Decode(true, 0u) == 0 && FirmwareFans.Decode(true, 2550u) == 2550 &&
              FirmwareFans.Decode(false, 0u) == null && FirmwareFans.Decode(true, null) == null &&
              FirmwareFans.Decode(null, 0u) == null && FirmwareFans.Decode(true, uint.MaxValue) == null,
              "A failed firmware call must never produce a zero reading");
        Console.WriteLine("PASS: firmware status and speed validation");
    }

    private static void CheckRecovery(int expectedRows)
    {
        static void Twice(string name, Action load, Action save, Func<bool> valid)
        {
            string path = Path.Combine(AppContext.BaseDirectory, name);
            save();
            save();
            byte[] backup = File.ReadAllBytes(path + ".bak");
            string badRow = name switch
            {
                "HardwareHistory.json" => """{"Points":[null]}""",
                "TrafficHistory.json" => """{"History":{"2025-06-01":null}}""",
                _ => """{"MonitorItems":[null]}"""
            };
            foreach (string damage in new[] { "{", "{}", badRow })
            {
                File.WriteAllText(path, damage);
                load();
                Check(valid(), $"Failed to recover {name}");
                save();
                Check(File.ReadAllBytes(path + ".bak").SequenceEqual(backup), $"Overwrote valid backup of {name}");
                load();
                Check(valid(), $"Failed to persist recovered {name}");
            }
            Check(!File.Exists(path + ".tmp"), $"Uncommitted temporary file for {name}");
        }

        Twice("HardwareHistory.json", HardwareHistoryLogger.Load, HardwareHistoryLogger.Save,
            () => HardwareHistoryLogger.GetPoints(DateTime.MinValue).Count == expectedRows);
        TrafficLogger.Load();
        const string day = "2025-06-01";
        TrafficLogger.Data.History[day] = new DailyRecord { Upload = 123, Download = 987654 };
        Twice("TrafficHistory.json", TrafficLogger.Load, TrafficLogger.Save,
            () => TrafficLogger.Data.History.GetValueOrDefault(day) is { Upload: 123, Download: 987654 });
        var config = SettingsHelper.Load();
        config.TaskbarFontScalePercent = 135;
        Twice("settings.json", () => config = SettingsHelper.Load(),
            () => Check(config.TrySave(out _), "Settings write failed"), () => config.TaskbarFontScalePercent == 135);
        Console.WriteLine("PASS: three corruptions with intervening saves for settings, traffic and hardware history");
    }

    private static void CheckHoverOnly()
    {
        var cfg = Settings.Load().DeepClone();
        cfg.ShowTaskbar = cfg.TaskbarHoverShowAll = true;
        cfg.HoverKeys = ["GPU.Clock"];
        foreach (var item in cfg.MonitorItems) item.VisibleInPanel = item.VisibleInTaskbar = false;
        HardwareHistoryLogger.Load();
        var reads = new List<string>();
        HardwareHistoryLogger.RecordSnapshot(cfg, key => { reads.Add(key); return 1650; });
        Check(reads.SequenceEqual(["GPU.Clock"]), "Hover-only sampling");
        Check(HardwareHistoryLogger.GetPoints(DateTime.Now.AddMinutes(-2)).Any(p =>
            p.Values.TryGetValue("GPU.Clock", out var v) && v.Avg == 1650), "Hover-only frequency history");
        cfg.TaskbarHoverShowAll = false;
        HardwareHistoryLogger.Load();
        HardwareHistoryLogger.RecordSnapshot(cfg, key => { reads.Add(key); return 1700; });
        Check(reads.Count == 1, "Disabled popup still sampled");
        Console.WriteLine("PASS: hover-only GPU frequency recorded and disabled correctly");
    }

    private static void CheckFilters()
    {
        string[] keys = ["CPU.Temp","CPU.Power","GPU.Temp","GPU.Power","NET.Up","NET.Down","MEM.Load","GPU.VRAM"];
        foreach (bool popup in new[] { false, true })
        foreach (string scope in new[] { "GPU", "风扇", "xyz000", "" })
        foreach (bool add in new[] { false, true })
        {
            var cfg = Settings.Load().DeepClone();
            cfg.Language = "zh";
            cfg.HoverKeys = MetricCatalog.NormalizeHover(keys);
            foreach (var item in cfg.MonitorItems)
            {
                int index = Array.IndexOf(keys, item.Key);
                item.VisibleInTaskbar = index >= 0;
                item.TaskbarSortIndex = index + 1;
            }
            var before = popup ? cfg.HoverKeys : keys;
            using var form = new SettingsForm(cfg, null, null!);
            _ = form.Handle;
            form.SwitchPage(popup ? "Hover" : "Taskbar");
            var search = form.Controls.OfType<TextBox>().Single();
            if (scope == "GPU") Click(form, scope);
            else search.Text = scope;
            var shown = form.Controls.Cast<Control>().Select(c => c.AccessibleDescription)
                .OfType<string>().Where(MetricCatalog.All.Contains).ToArray();
            int expected = scope switch { "GPU" => 6, "风扇" => 3, "xyz000" => 0, _ => MetricCatalog.All.Length };
            Check(shown.Length == expected, $"Unexpected match count for {scope}: {shown.Length}");
            string command = (add ? "全选" : "清空") + (scope == "" ? "" : "结果");
            Check(Button(form, command).Enabled == (expected > 0), "Empty match actions must be disabled");
            Click(form, command);
            form.CommitDraft();
            var after = popup ? cfg.HoverKeys : cfg.MonitorItems.Where(m => m.VisibleInTaskbar)
                .OrderBy(m => m.TaskbarSortIndex).Select(m => m.Key).ToArray();
            Check(after.ToHashSet().SetEquals(add ? before.Union(shown) : before.Except(shown)), "Filter changed hidden metrics");
            Check(after.Except(shown).SequenceEqual(before.Except(shown)), "Hidden metrics changed order");
            if (scope == "GPU") Check(after.Length == (add ? 11 : 5), "Unexpected GPU count");
            if (scope == "GPU")
            {
                search.Text = "clock";
                Escape(form);
                Check(search.Text == "" && Button(form, "全选结果").Enabled, "Escape must clear text first");
                Escape(form);
                Check(!form.IsDisposed && Button(form, "全选").Enabled, "Escape must then reset category");
            }
        }
        Console.WriteLine("PASS: 16 scoped actions, hidden order, empty results and Escape");
    }

    private static void CheckPreview()
    {
        var cfg = Settings.Load().DeepClone();
        cfg.Language = "zh";
        cfg.EnableDialStrip = true;
        var requests = new List<string>();
        using var form = new SettingsForm(cfg, null, null!) { ReadCached = key => { requests.Add(key); return 42; } };
        _ = form.Handle;
        form.SwitchPage("Order");
        var before = requests.ToArray();
        Check(before.Length == 8, "Inline preview");
        requests.Clear();
        typeof(SettingsForm).GetMethod("Swap", Instance)!.Invoke(form, [0, 1]);
        (before[0], before[1]) = (before[1], before[0]);
        Check(requests.SequenceEqual(before), "Swap did not update the preview");
        form.SwitchPage("Taskbar");
        Click(form, "全选");
        form.SwitchPage("Order");
        requests.Clear();
        Click(form, "预览");
        Check(requests.SequenceEqual(MetricCatalog.All.Where(key => !key.StartsWith("DASH."))), "Expanded preview missed metrics");
        Escape(form);
        Check(Button(form, "预览").Enabled, "Escape failed to return to the tile layout");
        Check(MetricUtils.GetUnitStr("MEM.Load", 50, MetricUtils.UnitContext.Panel, 0) == "%", "Draft memory format");
        Console.WriteLine("PASS: preview, reordering, draft units and all 32 slots");
    }

    private static void CheckGaps()
    {
        foreach (int minutes in new[] { 1, 5, 60 })
        {
            using var chart = new TrendChartControl { Size = new Size(940, 312), BucketMinutes = minutes, Threshold = 80 };
            var start = new DateTime(2025, 5, 24, 9, 0, 0);
            var series = new TrendChartSeries { Key = "GPU.Temp", Label = "GPU", Unit = "°C", Color = Color.Aqua,
                Points = new[] { 0, 1, 2, 8, 9, 10 }.Select(i => new TrendChartPoint {
                    Time = start.AddMinutes(i * minutes), Avg = 40 + i, Min = 39, Max = 85, Count = 6
                }).ToList() };
            chart.SetSeries([series]);
            using var image = new Bitmap(chart.Width, chart.Height);
            chart.DrawToBitmap(image, chart.ClientRectangle);
            var type = typeof(TrendChartControl);
            var plot = (Rectangle)type.GetField("_plot", Instance)!.GetValue(chart)!;
            DateTime? Hover(int slot)
            {
                int x = plot.Left + (int)Math.Round(slot * plot.Width / 10d);
                type.GetMethod("OnMouseMove", Instance)!.Invoke(chart,
                    [new MouseEventArgs(MouseButtons.None, 0, x, plot.Top + 48, 0)]);
                return (DateTime?)type.GetField("_hoverTime", Instance)!.GetValue(chart);
            }
            Check(Hover(1) == start.AddMinutes(minutes) && Hover(5) == null && Hover(8) == start.AddMinutes(8 * minutes),
                $"Incorrect gap hover at {minutes} min");
        }
        Console.WriteLine("PASS: chart hover before, within and after gaps at 1, 5 and 60 min");
    }
}
