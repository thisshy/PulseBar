using System.Globalization;
using LiteMonitor.src.Core;
using LiteMonitor.src.UI;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor;

public enum HistoryViewMode { Daily, Weekly, Monthly, Quarterly, Yearly }

public class TrafficHistoryForm : Form
{
    private readonly Settings _cfg;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly SummaryBand _dash;
    private readonly Label _summary;
    private readonly HistoryGrid _grid;
    private readonly Dictionary<HistoryViewMode,SurfaceButton> _views=new();
    private HistoryViewMode _mode;
    private DateTime _lastDay;
    private (long up,long down) _lastTotal;
    private int _ticks;

    private int S(int value) => (int)Math.Round(value*DeviceDpi/96.0);
    private string T(string zh,string en)=>_cfg.Language.StartsWith("zh",StringComparison.OrdinalIgnoreCase)?zh:en;
    private static string Bytes(long value)=>MetricUtils.FormatDataSize(value);

    public TrafficHistoryForm(Settings cfg)
    {
        _cfg=cfg;
        DoubleBuffered=true;
        HistoryStyle.Window(this,T("流量统计","Traffic history"),880,622);
        Padding=new Padding(S(17),S(14),S(17),S(8));
        SuspendLayout();
        _dash=new SummaryBand{ Dock=DockStyle.Top,Height=S(84) };
        var tools=new Panel{ Dock=DockStyle.Top,Height=S(49) };
        string[] zh=["按日","按周","按月","按季","按年"];
        string[] en=["Day","Week","Month","Quarter","Year"];
        foreach(var mode in Enum.GetValues<HistoryViewMode>())
        {
            int i=(int)mode;
            var b=new SurfaceButton{Text=T(zh[i],en[i]),Bounds=new Rectangle(S(75*i),S(2),S(72),S(34))};
            b.Click+=(_,_)=>{if(_mode!=mode){_mode=mode;Reload();}};
            tools.Controls.Add(b);
            _views.Add(mode,b);
        }
        var key=new Label { AutoSize=false,Width=S(270),Dock=DockStyle.Right,
            TextAlign=ContentAlignment.MiddleRight,Padding=new Padding(0,0,S(9),S(10)),
            Text=T("点列名排序  ·  单位自动换算","Click a heading to sort") };
        tools.Controls.Add(key);
        _summary=new Label{Dock=DockStyle.Bottom,Height=S(41),TextAlign=ContentAlignment.MiddleRight,Padding=new Padding(0,0,S(9),0)};
        _grid=new HistoryGrid(S(39),S(37),S(11)){Dock=DockStyle.Fill};
        _grid.Column("Date",T("时间段","Period"),102,true);
        _grid.Column("Up",T("上传","Upload"),85);
        _grid.Column("Down",T("下载","Download"),85);
        _grid.Column("Total",T("总计","Total"),90);
        _grid.Column("Chart",T("上传与下载","Upload / download"),142);
        _grid.CellPainting+=DrawBar;
        _grid.SortCompare+=Compare;
        Controls.AddRange([_grid,_summary,tools,_dash]);
        ResumeLayout(true);
        RefreshPalette();
        _timer=new(){Interval=1000};
        _timer.Tick+=(_,_)=>{
            if (!Visible || WindowState==FormWindowState.Minimized) return;
            UpdateStats();
            if (_lastDay!=DateTime.Today || (++_ticks%15==0 && _lastTotal!=TrafficLogger.GetTodayStats())) Reload();
        };
        _timer.Start();
    }

    internal void RefreshPalette()
    {
        HistoryStyle.Palette(this,_grid);
        _summary.ForeColor=Title;
        _grid.Columns["Up"]!.DefaultCellStyle.ForeColor=Ice;
        _grid.Columns["Down"]!.DefaultCellStyle.ForeColor=Mint;
        Reload();
        UpdateStats();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer?.Dispose();
        base.Dispose(disposing);
    }

    private void UpdateStats()
    {
        var today=TrafficLogger.GetTodayStats();
        _dash.Set(new(T("本次上传","Session upload"),Bytes(_cfg.SessionUploadBytes),Ice),
            new(T("本次下载","Session download"),Bytes(_cfg.SessionDownloadBytes),Mint),
            new(T("今日上传","Uploaded today"),Bytes(today.up),Ice),
            new(T("今日下载","Downloaded today"),Bytes(today.down),Mint));
    }

    private void Reload()
    {
        foreach(var (mode,button) in _views)
        {
            button.Active=mode==_mode;
            button.Invalidate();
        }
        _lastTotal=TrafficLogger.GetTodayStats();
        _lastDay=DateTime.Today;
        var list=AggregateData(TrafficLogger.HistorySnapshot(),_mode);
        long max=list.Count==0 ? 1 : Math.Max(1,list.Max(x=>x.Total));
        double threshold=list.Count==0 ? 0 : Math.Max(list.Average(x=>x.Total)*2,1073741824);
        var column=_grid.SortedColumn;
        var direction=_grid.SortOrder;
        var first=_grid.FirstDisplayedScrollingRowIndex;
        var selected=_grid.SelectedRows.Count==0 ? null : (_grid.SelectedRows[0].Tag as DisplayItem)?.DateLabel;
        _grid.SuspendLayout();
        try
        {
            _grid.Rows.Clear();
            long up=0,down=0;
            foreach(var item in list)
            {
                item.Maximum=max;
                var row=_grid.Rows[_grid.Rows.Add(item.DateLabel,Bytes(item.Upload),Bytes(item.Download),Bytes(item.Total),"")];
                row.Tag=item;
                if(item.Total>threshold)
                {
                    row.Cells["Total"].Style.ForeColor=Amber;
                    row.Cells["Total"].ToolTipText=T("超过平均流量两倍，且大于 1 GB","Over twice the average and above 1 GB");
                }
                up+=item.Upload;
                down+=item.Download;
            }
            if(column!=null && direction!=SortOrder.None)
                _grid.Sort(column,direction==SortOrder.Descending ? System.ComponentModel.ListSortDirection.Descending : System.ComponentModel.ListSortDirection.Ascending);
            _grid.ClearSelection();
            if(selected!=null)
                foreach(DataGridViewRow row in _grid.Rows)
                    if((row.Tag as DisplayItem)?.DateLabel==selected) {row.Selected=true;break;}
            if(first>=0 && first<_grid.RowCount) _grid.FirstDisplayedScrollingRowIndex=first;
            _summary.Text=list.Count==0 ? T("暂无流量记录","No traffic recorded yet") :
                T($"合计   {list.Count} 条",$"{list.Count} periods")+"      ↑ "+Bytes(up)+"      ↓ "+Bytes(down)+"      "+T("总计  ","Total  ")+Bytes(up+down);
        }
        finally { _grid.ResumeLayout(); }
    }

    private void Compare(object? sender,DataGridViewSortCompareEventArgs e)
    {
        if(_grid.Rows[e.RowIndex1].Tag is not DisplayItem a || _grid.Rows[e.RowIndex2].Tag is not DisplayItem b) return;
        e.SortResult=e.Column.Name switch {
            "Date"=>a.SortDate.CompareTo(b.SortDate),"Up"=>a.Upload.CompareTo(b.Upload),
            "Down"=>a.Download.CompareTo(b.Download),_=>a.Total.CompareTo(b.Total) };
        e.Handled=true;
    }

    private void DrawBar(object? sender,DataGridViewCellPaintingEventArgs e)
    {
        if(e.ColumnIndex!=4 || e.RowIndex<0 || e.Graphics==null || _grid.Rows[e.RowIndex].Tag is not DisplayItem item) return;
        e.Paint(e.CellBounds,DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
        var r=e.CellBounds;
        float h=S(7),x=r.X+S(13),y=r.Y+(r.Height-h)/2,w=r.Width-S(26);
        if(w>0)
        {
            var g=e.Graphics;
            var state=g.Save();
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Box(g,new(x,y,w,h),h/2,Edge);
            if(item.Total>0)
            {
                float len=Math.Max(h,w*item.Total/item.Maximum);
                using var shape=Round(x,y,len,h,h/2);
                g.SetClip(shape,System.Drawing.Drawing2D.CombineMode.Intersect);
                using var upload=new SolidBrush(Ice);
                using var download=new SolidBrush(Mint);
                g.FillRectangle(download,x,y,len,h);
                g.FillRectangle(upload,x,y,len*item.Upload/item.Total,h);
            }
            g.Restore(state);
        }
        e.Handled=true;
    }

    private List<DisplayItem> AggregateData(Dictionary<string, DailyRecord> raw, HistoryViewMode mode)
    {
        var source = raw.Select(x => { DateTime.TryParse(x.Key, out var d); return new { D = d, V = x.Value }; }).Where(x => x.D != DateTime.MinValue).ToList();
        return source.GroupBy(x => GetKey(x.D, mode))
            .Select(g => new DisplayItem
            {
                DateLabel = g.Key,
                SortDate = g.Max(x => x.D),
                Upload = g.Sum(x => x.V.Upload),
                Download = g.Sum(x => x.V.Download)
            })
            .OrderByDescending(x => x.SortDate).ToList();
    }

    private string GetKey(DateTime d, HistoryViewMode m) => m switch
    {
        HistoryViewMode.Daily => d.ToString("yyyy-MM-dd"),
        HistoryViewMode.Weekly => $"{d.Year}-W{CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(d, CalendarWeekRule.FirstDay, DayOfWeek.Monday):00}",
        HistoryViewMode.Monthly => d.ToString("yyyy-MM"),
        HistoryViewMode.Quarterly => $"{d.Year}-Q{(d.Month - 1) / 3 + 1}",
        HistoryViewMode.Yearly => d.ToString("yyyy"),
        _ => d.ToString("yyyy-MM-dd")
    };

    private sealed class DisplayItem
    {
        public string DateLabel="";
        public DateTime SortDate;
        public long Upload,Download,Maximum;
        public long Total=>Upload+Download;
    }
}
