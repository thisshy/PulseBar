using static LiteMonitor.src.UI.PanelArt;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace LiteMonitor
{
    public class TrendChartPoint
    {
        public DateTime Time { get; set; }
        public float Avg { get; set; }
        public float Max { get; set; }
        public float Min { get; set; }
        public int Count { get; set; }
    }

    public class TrendChartSeries
    {
        public string Key { get; set; } = "";
        public string Label { get; set; } = "";
        public string Unit { get; set; } = "";
        public Color Color { get; set; }
        public List<TrendChartPoint> Points { get; set; } = new List<TrendChartPoint>();
    }

    public class TrendChartControl : Control
    {
        private static Color _gridColor=>SoftLine;
        private static Color _axisColor=>Edge;
        private static Color _textColor=>LiteMonitor.src.UI.PanelArt.Title;
        private static Color _dimTextColor=>Muted;
        private readonly List<TrendChartSeries> _visible=[];
        private DateTime[] _times=[];
        private Bitmap? _layer;
        private Rectangle _plot;
        private (float Min,float Max) _range;
        private DateTime _start,_end;
        private float? _threshold;
        private string _title="", _empty="暂无历史数据";
        private readonly List<TrendChartSeries> _series = new List<TrendChartSeries>();
        private readonly HashSet<string> _hiddenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<LegendHit> _legendHits = new List<LegendHit>();

        internal int BucketMinutes { get; set; }
        private DateTime? _hoverTime;
        private bool Break(DateTime before,DateTime after) =>
            BucketMinutes>0 && (after-before).TotalMinutes>1.5*BucketMinutes;
        private string? _highlightKey;
        private int _legendRows = 1;

        public float? Threshold { get=>_threshold; set {if(_threshold!=value){_threshold=value;ResetLayer();}} }
        public string Title {get=>_title;set {if(_title!=value){_title=value;ResetLayer();}}}
        public string EmptyText {get=>_empty;set {if(_empty!=value){_empty=value;ResetLayer();}}}
        public string? HighlightKey => _highlightKey;

        public TrendChartControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Sheet;
            ForeColor = _textColor;
            Font = new Font("Microsoft YaHei UI", 9F);
        }

        private void ResetLayer()
        {
            _layer?.Dispose();
            _layer=null;
            Invalidate();
        }

        private void IndexTimes()
        {
            _visible.Clear();
            _visible.AddRange(_series.Where(s=>!_hiddenKeys.Contains(s.Key)));
            _times=_visible.SelectMany(s=>s.Points).Select(v=>v.Time).Distinct().Order().ToArray();
            if(_hoverTime.HasValue && Array.BinarySearch(_times,_hoverTime.Value)<0) _hoverTime=null;
            ResetLayer();
        }

        protected override void OnSizeChanged(EventArgs e) {base.OnSizeChanged(e);ResetLayer();}
        protected override void OnFontChanged(EventArgs e) {base.OnFontChanged(e);ResetLayer();}
        protected override void Dispose(bool disposing)
        {
            if(disposing){_layer?.Dispose();_layer=null;}
            base.Dispose(disposing);
        }

        public void SetSeries(IEnumerable<TrendChartSeries> series)
        {
            _series.Clear();
            _series.AddRange(series.Where(s => s.Points.Count > 0));
            _hiddenKeys.RemoveWhere(key => !_series.Any(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase)));

            if (!string.IsNullOrEmpty(_highlightKey) && !_series.Any(s => s.Key.Equals(_highlightKey, StringComparison.OrdinalIgnoreCase)))
            {
                _highlightKey = null;
            }

            if(_series.Count>0 && _series.All(s=>_hiddenKeys.Contains(s.Key))) _hiddenKeys.Clear();
            IndexTimes();
        }

        public void SetHighlightedSeries(string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                if (_highlightKey == null) return;
                _highlightKey = null;
                ResetLayer();
                return;
            }

            if(_hiddenKeys.Remove(key)) IndexTimes();
            if (_highlightKey != null && _highlightKey.Equals(key, StringComparison.OrdinalIgnoreCase)) return;

            _highlightKey = key;
            ResetLayer();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            string? legendKey = HitTestLegend(e.Location);
            if (legendKey == null) return;

            bool isHidden = _hiddenKeys.Contains(legendKey);
            if (!isHidden && _visible.Count <= 1) return;

            if (isHidden)
            {
                _hiddenKeys.Remove(legendKey);
            }
            else
            {
                _hiddenKeys.Add(legendKey);
                if (_highlightKey != null && _highlightKey.Equals(legendKey, StringComparison.OrdinalIgnoreCase))
                    _highlightKey = null;
            }

            _hoverTime = null;
            IndexTimes();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var legend=HitTestLegend(e.Location);
            Cursor=legend==null ? Cursors.Default : Cursors.Hand;
            DateTime? time=null;
            if(_layer!=null && _times.Length>0 && legend==null && _plot.Contains(e.Location))
            {
                var wanted=_start.AddTicks((long)((double)(e.X-_plot.Left)/_plot.Width*(_end-_start).Ticks));
                int idx=Array.BinarySearch(_times,wanted);
                if (idx<0)
                {
                    idx=Math.Min(~idx,_times.Length-1);
                    if(idx>0 && wanted-_times[idx-1] < _times[idx]-wanted) idx--;
                }
                if (BucketMinutes<=0 || Math.Abs((wanted-_times[idx]).TotalMinutes)<=.5*BucketMinutes)
                    time=_times[idx];
            }
            if(time==_hoverTime) return;
            _hoverTime=time;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Cursor=Cursors.Default;
            if(!_hoverTime.HasValue) return;
            _hoverTime=null;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if(Width<2 || Height<2) return;
            if(_layer==null)
            {
                _layer=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                _layer.SetResolution(DeviceDpi,DeviceDpi);
                using var canvas=Graphics.FromImage(_layer);
                canvas.Clear(Sheet);
                canvas.SmoothingMode=SmoothingMode.AntiAlias;
                canvas.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                DrawTitleAndLegend(canvas);
                _plot=GetPlotRect();
                if (_times.Length==0) DrawEmptyText(canvas);
                else
                {
                    _range=GetValueRange();
                    _start=_times[0];_end=_times[^1];
                    if(_start==_end) _end=_start.AddMinutes(1);
                    DrawGrid(canvas,_plot,_range.Min,_range.Max,_start,_end);
                    DrawGaps(canvas,_plot);
                    DrawThreshold(canvas,_plot,_range.Min,_range.Max);
                    DrawLines(canvas,_plot,_range.Min,_range.Max,_start,_end);
                }
            }
            e.Graphics.DrawImageUnscaled(_layer,0,0);
            if(_hoverTime.HasValue && _times.Length>0)
                DrawHover(e.Graphics,_plot,_range.Min,_range.Max,_start,_end);
        }

        private Rectangle GetPlotRect()
        {
            int left = Width < S(520) ? S(46) : S(54);
            int right = Width < S(520) ? S(26) : S(45);
            int bottom = Height < S(280) ? S(32) : S(42);
            int top = S(48 + Math.Max(0, _legendRows - 1) * 22);

            return new Rectangle(
                left,
                top,
                Math.Max(S(80), Width - left - right),
                Math.Max(S(10), Height - top - bottom));
        }

        private void DrawEmptyText(Graphics g)
        {
            using var dimBrush = new SolidBrush(_dimTextColor);
            var size = g.MeasureString(EmptyText, Font);
            g.DrawString(EmptyText, Font, dimBrush, (Width - size.Width) / 2, (Height - size.Height) / 2);
        }

        private void DrawTitleAndLegend(Graphics g)
        {
            _legendHits.Clear();

            using var titleBrush = new SolidBrush(_textColor);
            using var dimBrush = new SolidBrush(_dimTextColor);
            using var titleFont = new Font(Font, FontStyle.Bold);

            if (!string.IsNullOrEmpty(Title))
                g.DrawString(Title, titleFont, titleBrush, S(16), S(12));

            int maxRight = Math.Max(S(180), Width - S(16));
            int x = Math.Max(S(160), (int)g.MeasureString(Title, titleFont).Width + S(30));
            int y = S(13);
            int rowHeight = S(22);
            int rows = 1;

            foreach (var s in _series)
            {
                int textWidth = (int)g.MeasureString(s.Label, Font).Width;
                int itemWidth = Math.Min(S(170), Math.Max(S(82), textWidth + S(48)));

                if (x + itemWidth > maxRight && x > S(16))
                {
                    x = S(16);
                    y += rowHeight;
                    rows++;
                }

                bool hidden = _hiddenKeys.Contains(s.Key);
                bool highlighted = IsHighlighted(s);
                Color lineColor = hidden ? Color.FromArgb(80, s.Color) : s.Color;
                Color textColor = hidden ? Color.FromArgb(105, _dimTextColor) : (highlighted ? _textColor : _dimTextColor);

                using var pen = new Pen(lineColor, hidden ? Math.Max(1f, SF(1)) : Math.Max(1f, SF(2)));
                if (hidden) pen.DashStyle = DashStyle.Dot;
                g.DrawLine(pen, x, y + S(9), x + S(18), y + S(9));

                var textRect = new RectangleF(x + S(24), y - S(4), itemWidth - S(28), rowHeight);
                using var brush = new SolidBrush(textColor);
                using var format = new StringFormat
                {
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(s.Label, Font, brush, textRect, format);

                if (highlighted)
                {
                    using var border = new Pen(Color.FromArgb(120, s.Color), 1);
                    using var ring=Round(x-S(5),y-S(3),itemWidth,rowHeight, SF(6));
                    g.DrawPath(border,ring);
                }

                _legendHits.Add(new LegendHit { Key = s.Key, Bounds = new Rectangle(x - S(6), y - S(5), itemWidth + S(4), rowHeight) });
                x += itemWidth + S(6);
            }

            _legendRows = Math.Max(1, rows);
        }

        private void DrawGrid(Graphics g, Rectangle plot, float minValue, float maxValue, DateTime minTime, DateTime maxTime)
        {
            using var gridPen = new Pen(_gridColor, 1);
            using var axisPen = new Pen(_axisColor, 1);
            using var textBrush = new SolidBrush(_dimTextColor);

            g.DrawLine(axisPen,plot.Left,plot.Bottom,plot.Right,plot.Bottom);

            int ySteps = plot.Height < S(180) ? 3 : 4;
            for (int i = 0; i <= ySteps; i++)
            {
                float y = plot.Top + plot.Height * i / (float)ySteps;
                g.DrawLine(gridPen, plot.Left, y, plot.Right, y);

                float value = maxValue - (maxValue - minValue) * i / ySteps;
                string text = FormatAxisValue(value);
                var size = g.MeasureString(text, Font);
                g.DrawString(text, Font, textBrush, plot.Left - size.Width - S(6), y - size.Height / 2);
            }

            int xSteps = Math.Clamp((int)(maxTime-minTime).TotalMinutes,1,plot.Width < S(360) ? 2 : 4);
            for (int i = 0; i <= xSteps; i++)
            {
                float x = plot.Left + plot.Width * i / (float)xSteps;


                DateTime t = minTime.AddSeconds((maxTime - minTime).TotalSeconds * i / xSteps);
                string label = FormatTimeLabel(t, maxTime - minTime);
                var size = g.MeasureString(label, Font);
                g.DrawString(label, Font, textBrush, x - size.Width / 2, plot.Bottom + S(8));
            }
        }

        private bool Chinese => LiteMonitor.src.Core.LanguageManager.CurrentLang.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        private void DrawGaps(Graphics g,Rectangle plot)
        {
            if(BucketMinutes<=0 || _times.Length<2) return;
            using var shade=new SolidBrush(Color.FromArgb(12,Muted));
            using var label=new SolidBrush(Muted);
            using var dash=new Pen(Color.FromArgb(115,Muted),1){DashStyle=DashStyle.Dash};
            for(int i=1;i<_times.Length;i++)
            {
                var before=_times[i-1];var after=_times[i];
                if(!Break(before,after)) continue;
                float l=TimeToX(before.AddMinutes(.5*BucketMinutes),plot,_start,_end);
                float r=TimeToX(after.AddMinutes(-.5*BucketMinutes),plot,_start,_end);
                if(r-l<S(2)) continue;
                g.FillRectangle(shade,l,plot.Top,r-l,plot.Height);
                if(r-l<S(38)) continue;
                g.DrawLine(dash,l,plot.Top,l,plot.Bottom);
                g.DrawLine(dash,r,plot.Top,r,plot.Bottom);
                int mins=(int)Math.Round((after-before).TotalMinutes)-BucketMinutes;
                string unit=mins%60==0 ? (Chinese?$"{mins/60} 小时":$"{mins/60} h"):(Chinese?$"{mins} 分钟":$"{mins} min");
                string msg=Chinese?$"{unit}无记录":$"No data · {unit}";
                var extent=g.MeasureString(msg,Font);
                if(r-l>extent.Width+S(24))
                {
                    float x=(l+r-extent.Width)/2, y=plot.Top+(plot.Height-extent.Height)/2f;
                    Box(g,new(x-S(9),y-S(4),extent.Width+S(18),extent.Height+S(8)),S(7),Surface);
                    g.DrawString(msg,Font,label,x,y);
                }
            }
        }

        private void DrawThreshold(Graphics g, Rectangle plot, float minValue, float maxValue)
        {
            if (!Threshold.HasValue || Threshold.Value < minValue || Threshold.Value > maxValue) return;

            float y = ValueToY(Threshold.Value, plot, minValue, maxValue);
            using var pen = new Pen(Color.FromArgb(170, Coral), Math.Max(1f, SF(1))) { DashStyle = DashStyle.Dash };
            string reference=(Chinese?"参考 ":"Ref. ")+FormatAxisValue(Threshold.Value)+"°C";
            float width=g.MeasureString(reference,Font).Width;
            if (width+S(65)<plot.Width && y>plot.Top+S(9))
            {
                using var brush=new SolidBrush(Coral);
                g.DrawString(reference,Font,brush,plot.Right-width,y-Font.GetHeight(g)/2f);
                g.DrawLine(pen,plot.Left,y,plot.Right-width-S(8),y);
            }
            else g.DrawLine(pen, plot.Left, y, plot.Right, y);
        }

        private void DrawLines(Graphics g, Rectangle plot, float minValue, float maxValue, DateTime minTime, DateTime maxTime)
        {
            bool hasHighlight = !string.IsNullOrEmpty(_highlightKey);
            var orderedSeries = _visible
                .OrderBy(s => IsHighlighted(s) ? 1 : 0)
                .ToList();

            foreach (var s in orderedSeries)
            {
                if (s.Points.Count == 0) continue;

                bool highlighted = IsHighlighted(s);
                Color color = hasHighlight && !highlighted ? Color.FromArgb(95, s.Color) : s.Color;
                float width = highlighted ? Math.Max(2f, SF(3)) : Math.Max(1f, SF(2));
                using var pen=new Pen(color,width){LineJoin=LineJoin.Round};
                using var head=new SolidBrush(color);
                using var shade=highlighted || _visible.Count==1 ?
                    new LinearGradientBrush(plot,Color.FromArgb(60,s.Color),Color.FromArgb(0,s.Color),90) : null;
                // BuildSeries supplies one sorted point per non-empty bucket.
                for(int first=0;first<s.Points.Count;)
                {
                    int next=first+1;
                    while(next<s.Points.Count && !Break(s.Points[next-1].Time,s.Points[next].Time)) next++;
                    var points=new PointF[next-first];
                    for(int i=first;i<next;i++)
                    {
                        var p=s.Points[i];
                        points[i-first]=new PointF(TimeToX(p.Time,plot,minTime,maxTime),ValueToY(p.Avg,plot,minValue,maxValue));
                    }
                    if(points.Length>1)
                    {
                        if(shade!=null)
                        {
                            using var fill=new GraphicsPath();
                            fill.AddLines(points);
                            fill.AddLine(points[^1].X,plot.Bottom,points[0].X,plot.Bottom);
                            fill.CloseFigure();
                            g.FillPath(shade,fill);
                        }
                        g.DrawLines(pen,points);
                    }
                    float r=points.Length==1 && highlighted?SF(4):SF(2.8f);
                    g.FillEllipse(head,points[^1].X-r,points[^1].Y-r,r*2,r*2);
                    if(first>0 && points.Length>1) g.FillEllipse(head,points[0].X-r,points[0].Y-r,r*2,r*2);
                    first=next;
                }
            }
        }

        private void DrawHover(Graphics g,Rectangle plot,float lo,float hi,DateTime start,DateTime end)
        {
            if (_hoverTime is not DateTime time) return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float x=TimeToX(time,plot,start,end);
            using var guide=new Pen(Color.FromArgb(162,Muted),SF(1)){DashStyle=DashStyle.Dash};
            g.DrawLine(guide,x,plot.Top,x,plot.Bottom);
            float s=DeviceDpi/96f;
            int row=S(24), gap=S(13),w=Math.Min(S(205),plot.Width);
            int h=Math.Min(row*(1+_visible.Count)+gap,Math.Max(row,Height-4));
            float left=Math.Clamp(x+gap+w>plot.Right ? x-gap-w : x+gap,plot.Left,plot.Right-w);
            float top=Math.Max(0,Math.Min(plot.Top+gap,Height-h-1));
            Box(g,new(left,top,w,h),SF(10),Color.FromArgb(248,Surface),Edge);
            Label(g,time.ToString("MM-dd   HH:mm"),left+gap,top+gap+SF(5),w-gap*2,SF(12),Muted,false,StringAlignment.Near,true);
            int i=0;
            foreach(var series in _visible)
            {
                var points=series.Points;
                int a=0,b=points.Count;
                while(a<b){int m=(a+b)/2;if(points[m].Time<time) a=m+1; else b=m;}
                var p=a<points.Count && points[a].Time==time ? points[a] : null;
                float y=top+gap+SF(5)+row*(++i);
                Label(g,series.Label,left+gap,y,w*.51f,SF(12),series.Color);
                Label(g,p==null ? "—" : FormatValue(p.Avg,series.Unit),left+w*.55f,y,w*.45f-gap,SF(12.5f),_textColor,true,StringAlignment.Far,true);
                if(p==null) continue;
                float py=ValueToY(p.Avg,plot,lo,hi);
                Box(g,new(x-4*s,py-4*s,8*s,8*s),4*s,series.Color,Surface);
            }
        }

        private (float Min,float Max) GetValueRange()
        {
            float min=Threshold??float.MaxValue,max=Threshold??float.MinValue;
            foreach(var s in _visible)
                foreach(var p in s.Points)
                {
                    min=Math.Min(min,Math.Min(p.Min,p.Avg));
                    max=Math.Max(max,Math.Max(p.Max,p.Avg));
                }
            if(min>max) return (0,100);
            float margin=Math.Max(1,(max-min)*.12f);
            return (min<0 ? min-margin : Math.Max(0,min-margin),max+margin);
        }

        private bool IsHighlighted(TrendChartSeries s)
        {
            return _highlightKey != null && s.Key.Equals(_highlightKey, StringComparison.OrdinalIgnoreCase);
        }

        private string? HitTestLegend(Point location)
        {
            foreach (var hit in _legendHits)
            {
                if (hit.Bounds.Contains(location)) return hit.Key;
            }
            return null;
        }

        private static float TimeToX(DateTime time, Rectangle plot, DateTime minTime, DateTime maxTime)
        {
            double span = Math.Max(1, (maxTime - minTime).TotalSeconds);
            double pos = (time - minTime).TotalSeconds / span;
            return plot.Left + (float)(plot.Width * pos);
        }

        private static float ValueToY(float value, Rectangle plot, float minValue, float maxValue)
        {
            float span = Math.Max(0.0001f, maxValue - minValue);
            float pos = (value - minValue) / span;
            return plot.Bottom - plot.Height * pos;
        }

        private static string FormatAxisValue(float value)
        {
            if (value >= 100) return value.ToString("0");
            if (value >= 10) return value.ToString("0.#");
            return value.ToString("0.##");
        }

        private static string FormatValue(float value, string unit)
        {
            string val = value >= 100 ? value.ToString("0") : value.ToString("0.#");
            return string.IsNullOrEmpty(unit) ? val : val + unit;
        }

        private static string FormatTimeLabel(DateTime time, TimeSpan span)
        {
            return span.TotalDays >= 2 ? time.ToString("MM-dd HH:mm") : time.ToString("HH:mm");
        }

        private int S(int pixel)
        {
            return Math.Max(1, (int)Math.Round(pixel * (DeviceDpi > 0 ? DeviceDpi : 96) / 96f));
        }

        private float SF(float pixel)
        {
            return pixel * (DeviceDpi > 0 ? DeviceDpi : 96) / 96f;
        }

        private sealed class LegendHit
        {
            public string Key { get; set; } = "";
            public Rectangle Bounds { get; set; }
        }
    }
}
