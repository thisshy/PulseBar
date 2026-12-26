using LiteMonitor.src.UI;
using static LiteMonitor.src.UI.PanelArt;
using System.Globalization;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using LiteMonitor.src.Core;

namespace LiteMonitor
{
    public class HardwareTrendForm : Form
    {
        private enum TrendCategory { Temperature, Load, Power, Frequency, Fps }
        private enum TrendRange { Hour1, Day1, Day7 }

        private readonly Settings _cfg;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly List<(SurfaceButton Button, Func<bool> IsActive)> _options=new();
        private readonly TrendChartControl _chart;
        private readonly SummaryBand _summaryPanel;
        private readonly HistoryGrid _grid;
        private readonly SurfaceButton _export;
        private TrendCategory _category = TrendCategory.Temperature;
        private TrendRange _range = TrendRange.Hour1;
        private List<TrendChartSeries> _currentSeries=[];
        private string? _selectedSeriesKey;
        private bool _fillingGrid;
        private int S(int pixel) => (int)Math.Round(pixel*DeviceDpi/96f);

        public HardwareTrendForm(Settings cfg)
        {
            _cfg=cfg;
            DoubleBuffered=true;
            HistoryStyle.Window(this,T("监控历史","Monitor history"),970,702);
            SuspendLayout();
            Padding=new Padding(S(17),S(12),S(17),S(15));
            var tools=new Panel { Dock=DockStyle.Top, Height=S(50) };
            int left=0;
            void Choice(string text,Func<bool> active, Action action,int width)
            {
                var b=new SurfaceButton { Text=text,AccessibleName=text,Bounds=new Rectangle(S(left),0,S(width),S(34)) };
                b.Click+=(_,_)=>{if(active())return;action();LoadData();};
                _options.Add((b,active));
                tools.Controls.Add(b); left+=width+3;
            }
            string[] groups=[T("温度","Temp"),T("负载","Load"),T("功耗","Power"),T("频率","Clock"),"FPS"];
            foreach(var value in Enum.GetValues<TrendCategory>())
                Choice(groups[(int)value],()=>_category==value,()=>_category=value,61);
            left+=15;
            string[] spans=[T("1 小时","1 h"),T("24 小时","24 h"),T("7 天","7 d")];
            foreach(var value in Enum.GetValues<TrendRange>())
                Choice(spans[(int)value],()=>_range==value,()=>_range=value,67);
            _export=new SurfaceButton {Text=T("导出 CSV","Export CSV"),Primary=true,Size=new(S(104),S(34))};
            _export.Click+=(_,_)=>ExportCsv();
            tools.Controls.Add(_export);
            tools.SizeChanged+=(_,_)=>_export.Left=tools.Width-_export.Width;
            _summaryPanel=new SummaryBand { Dock=DockStyle.Top,Height=S(97) };
            _grid=new HistoryGrid(S(35),S(31),S(15)) {Dock=DockStyle.Bottom,Height=S(162)};
            _grid.Column("Name",T("指标","Metric"),140,true);
            _grid.Column("Current",T("最新","Latest"),85);
            _grid.Column("Avg",T("平均","Average"),85);
            _grid.Column("Max",T("最高","Max"),85);
            _grid.Column("Min",T("最低","Min"),85);
            _grid.Column("Count",T("样本","Samples"),70);
            _grid.SelectionChanged+=Grid_SelectionChanged;
            _grid.SortCompare+=(_,e)=>{
                if(e.Column.Index<1) return;
                if(_grid[e.Column.Index,e.RowIndex1].Tag is float a && _grid[e.Column.Index,e.RowIndex2].Tag is float b)
                {
                    e.SortResult=a.CompareTo(b);
                    e.Handled=true;
                }
            };
            _chart=new TrendChartControl {Dock=DockStyle.Fill,Font=Font,BackColor=Sheet};
            Controls.AddRange([_chart,_grid,_summaryPanel,tools]);
            ResumeLayout(true);
            _export.Left=tools.Width-_export.Width;
            LoadData();
            _timer=new() { Interval=15000 };
            _timer.Tick+=(_,_)=>{ if (Visible && WindowState!=FormWindowState.Minimized) LoadData(); };
            _timer.Start();
        }

        internal void RefreshPalette()
        {
            HistoryStyle.Palette(this,_grid);
            _chart.BackColor=Sheet;
            LoadData();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer?.Dispose();
            base.Dispose(disposing);
        }

        private void LoadData()
        {
            foreach (var (button,active) in _options)
            {
                bool selected=active();
                if(button.Active==selected) continue;
                button.Active=selected;
                button.Invalidate();
            }

            DateTime from = DateTime.Now - GetRangeSpan();
            int bucketMinutes = GetBucketMinutes();
            var raw = HardwareHistoryLogger.GetPoints(from);
            string[] keys = GetCurrentKeys();

            _currentSeries = keys
                .Select((key, index) => BuildSeries(raw, key, bucketMinutes, index))
                .Where(s => s.Points.Count > 0)
                .ToList();

            _chart.Title = GetCategoryTitle();
            _chart.Threshold = _category == TrendCategory.Temperature ? _cfg.AlertTempThreshold : null;
            _chart.EmptyText = HasEnabledMetricInCurrentCategory()
                ? T("暂无历史数据", "No history")
                : T("当前分类没有开启的监控项", "No enabled metrics in this group");
            _export.Enabled=_currentSeries.Count!=0;
            _chart.SetSeries(_currentSeries);

            FillSummary();
            FillGrid();
        }

        private TrendChartSeries BuildSeries(List<HardwareHistoryPoint> raw, string key, int bucketMinutes, int index)
        {
            var points = raw
                .Select(p => (p.Time, Found:p.Values.TryGetValue(key,out var v), Value:v))
                .Where(p => p.Found)
                .GroupBy(x => FloorBucket(x.Time, bucketMinutes))
                .Select(g =>
                {
                    int count = g.Sum(x => Math.Max(1, x.Value.Count));
                    float avg = count > 0
                        ? g.Sum(x => NormalizeValue(key, x.Value.Avg) * Math.Max(1, x.Value.Count)) / count
                        : 0;

                    return new TrendChartPoint
                    {
                        Time = g.Key,
                        Avg = avg,
                        Max = g.Max(x => NormalizeValue(key, x.Value.Max)),
                        Min = g.Min(x => NormalizeValue(key, x.Value.Min)),
                        Count = count
                    };
                })
                .OrderBy(p => p.Time)
                .ToList();

            return new TrendChartSeries
            {
                Key = key,
                Label = GetMetricLabel(key),
                Unit = GetUnit(key),
                Color = GetSeriesColor(index),
                Points = points
            };
        }

        private void FillSummary()
        {
            _summaryPanel.Visible=_currentSeries.Count>0;
            _summaryPanel.Set(_currentSeries.Select(s=>new SummaryBand.Item(s.Label,
                FormatMetric(s.Points[^1].Avg,s.Unit),s.Color,T("峰值  ","Peak  ")+FormatMetric(s.Points.Max(p=>p.Max),s.Unit))).ToArray());
        }

        private void FillGrid()
        {
            _fillingGrid = true;
            string? keyToRestore = _selectedSeriesKey;
            var sorted=_grid.SortedColumn;
            var direction=_grid.SortOrder;
            int selectedRowIndex = -1;

            try
            {
                _grid.Rows.Clear();

                foreach (var s in _currentSeries)
                {
                    int count = s.Points.Sum(p => Math.Max(1, p.Count));
                    float avg = count > 0 ? s.Points.Sum(p => p.Avg * Math.Max(1, p.Count)) / count : 0;
                    int idx = _grid.Rows.Add(
                        s.Label,
                        FormatMetric(s.Points.Last().Avg, s.Unit),
                        FormatMetric(avg, s.Unit),
                        FormatMetric(s.Points.Max(p => p.Max), s.Unit),
                        FormatMetric(s.Points.Min(p => p.Min), s.Unit),
                        count.ToString());

                    var cells=_grid.Rows[idx].Cells;
                    cells[1].Tag=s.Points[^1].Avg;
                    cells[2].Tag=avg;
                    cells[3].Tag=s.Points.Max(p=>p.Max);
                    cells[4].Tag=s.Points.Min(p=>p.Min);
                    cells[5].Tag=(float)count;
                    _grid.Rows[idx].Tag = s.Key;
                    _grid.Rows[idx].Cells["Name"].Style.ForeColor = s.Color;

                    if (!string.IsNullOrEmpty(keyToRestore) && s.Key.Equals(keyToRestore, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedRowIndex = idx;
                    }
                }

                if(sorted!=null && direction!=SortOrder.None)
                {
                    _grid.Sort(sorted,direction==SortOrder.Descending ? System.ComponentModel.ListSortDirection.Descending : System.ComponentModel.ListSortDirection.Ascending);
                    if(keyToRestore!=null) selectedRowIndex=_grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>r.Tag as string==keyToRestore)?.Index??-1;
                }
                _grid.ClearSelection();
                if (selectedRowIndex >= 0)
                {
                    _grid.Rows[selectedRowIndex].Selected = true;
                    _grid.CurrentCell = _grid.Rows[selectedRowIndex].Cells["Name"];
                }
                else
                {
                    _selectedSeriesKey = null;
                }
            }
            finally
            {
                _fillingGrid = false;
            }

            _chart.SetHighlightedSeries(selectedRowIndex >= 0 ? keyToRestore : null);
        }

        private void Grid_SelectionChanged(object? sender, EventArgs e)
        {
            if (_fillingGrid) return;

            var row = _grid.SelectedRows.Count > 0 ? _grid.SelectedRows[0] : _grid.CurrentRow;
            if (row?.Tag is string key)
            {
                _selectedSeriesKey = key;
                _chart.SetHighlightedSeries(key);
            }
            else
            {
                _selectedSeriesKey = null;
                _chart.SetHighlightedSeries(null);
            }
        }

        private void ExportCsv()
        {
            if (_currentSeries.Count == 0) return;

            using var dialog = new SaveFileDialog
            {
                Title = T("导出硬件趋势", "Export Hardware Trends"),
                Filter = "CSV (*.csv)|*.csv",
                FileName = $"HardwareTrend_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            var sb = new StringBuilder();
            sb.AppendLine("Time,Key,Name,Average,Max,Min,Unit,Samples");
            foreach (var s in _currentSeries)
            {
                foreach (var p in s.Points)
                {
                    sb.Append(p.Time.ToString("yyyy-MM-dd HH:mm")).Append(',')
                        .Append(EscapeCsv(s.Key)).Append(',')
                        .Append(EscapeCsv(s.Label)).Append(',')
                        .Append(p.Avg.ToString("0.###",CultureInfo.InvariantCulture)).Append(',')
                        .Append(p.Max.ToString("0.###",CultureInfo.InvariantCulture)).Append(',')
                        .Append(p.Min.ToString("0.###",CultureInfo.InvariantCulture)).Append(',')
                        .Append(EscapeCsv(s.Unit)).Append(',')
                        .Append(p.Count)
                        .AppendLine();
                }
            }

            try { File.WriteAllText(dialog.FileName,sb.ToString(),new UTF8Encoding(true)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }

        private string[] GetCurrentKeys()
        {
            return _category switch
            {
                TrendCategory.Temperature => HardwareHistoryLogger.TemperatureKeys,
                TrendCategory.Load => HardwareHistoryLogger.LoadKeys,
                TrendCategory.Power => HardwareHistoryLogger.PowerKeys,
                TrendCategory.Frequency => HardwareHistoryLogger.FrequencyKeys,
                TrendCategory.Fps => HardwareHistoryLogger.FpsKeys,
                _ => HardwareHistoryLogger.TemperatureKeys
            };
        }

        private bool HasEnabledMetricInCurrentCategory()
        {
            var keys = new HashSet<string>(GetCurrentKeys(), StringComparer.OrdinalIgnoreCase);
            return _cfg.MonitorItems.Any(item =>
                keys.Contains(item.Key) &&
                (item.VisibleInPanel || item.VisibleInTaskbar));
        }

        private string GetCategoryTitle()
        {
            return _category switch
            {
                TrendCategory.Temperature => T("温度趋势", "Temperature Trend"),
                TrendCategory.Load => T("负载趋势", "Load Trend"),
                TrendCategory.Power => T("功耗趋势", "Power Trend"),
                TrendCategory.Frequency => T("频率趋势", "Clock Trend"),
                TrendCategory.Fps => T("帧率趋势", "FPS Trend"),
                _ => T("硬件趋势", "Hardware Trend")
            };
        }

        private TimeSpan GetRangeSpan()
        {
            return _range switch
            {
                TrendRange.Hour1 => TimeSpan.FromHours(1),
                TrendRange.Day1 => TimeSpan.FromDays(1),
                TrendRange.Day7 => TimeSpan.FromDays(7),
                _ => TimeSpan.FromHours(1)
            };
        }

        private int GetBucketMinutes()
        {
            return _range switch
            {
                TrendRange.Hour1 => 1,
                TrendRange.Day1 => 5,
                TrendRange.Day7 => 60,
                _ => 1
            };
        }

        private string GetMetricLabel(string key)
        {
            var item = _cfg.MonitorItems.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            string label = item != null ? MetricLabelResolver.ResolveLabel(item) : "";
            if (string.IsNullOrWhiteSpace(label)) label = LanguageManager.T("Items." + key);
            return string.IsNullOrWhiteSpace(label) ? key : label;
        }

        private string GetUnit(string key)
        {
            var type = MetricUtils.GetType(key);
            return type switch
            {
                MetricType.Temperature => "°C",
                MetricType.Percent => "%",
                MetricType.Memory => "%",
                MetricType.Frequency => "GHz",
                MetricType.Power => "W",
                MetricType.FPS => "FPS",
                _ => ""
            };
        }

        private static float NormalizeValue(string key, float value)
        {
            return MetricUtils.GetType(key) == MetricType.Frequency ? value / 1000f : value;
        }

        private static DateTime FloorBucket(DateTime time, int bucketMinutes)
        {
            long ticks = TimeSpan.FromMinutes(bucketMinutes).Ticks;
            return new DateTime(time.Ticks / ticks * ticks);
        }

        private string FormatMetric(float value, string unit)
        {
            string text = unit == "GHz"
                ? value.ToString("0.0")
                : value >= 100 ? value.ToString("0") : value.ToString("0.#");

            return unit == "FPS" ? $"{text} FPS" : text + unit;
        }

        private static string EscapeCsv(string text)
        {
            if (text.Contains('"') || text.Contains(',') || text.Contains('\n'))
            {
                return "\"" + text.Replace("\"", "\"\"") + "\"";
            }
            return text;
        }

        private static Color GetSeriesColor(int index) => index switch {0=>Ice,1=>Lilac,2=>Mint,_=>Amber};
        private string T(string zh,string en) => _cfg.Language.StartsWith("zh",StringComparison.OrdinalIgnoreCase) ? zh : en;
    }
}
