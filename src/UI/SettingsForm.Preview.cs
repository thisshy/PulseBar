using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices.InfoService;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI;

public sealed partial class SettingsForm
{
    private bool _previewAll;
    private bool CanPreview => _tab==4 && !_orderHover && _draft.EnableDialStrip && Ordered.Count>0;
    private bool PreviewVisible => CanPreview && (Ordered.Count<=8 || _previewAll);
    private readonly List<List<Column>> _previewRows = [];
    private readonly List<Face> _sensorRows = [];

    private void BuildPreview()
    {
        _previewRows.Clear();
        MetricItem Item(string key) => new() { Key=key, BoundConfig=_draft.MonitorItems.First(i=>i.Key==key) };
        for (int i=0; i<Ordered.Count; i+=2)
        {
            if (i%8==0) _previewRows.Add([]);
            _previewRows[^1].Add(new Column {
                Top=Item(Ordered[i]),
                Bottom=i+1<Ordered.Count ? Item(Ordered[i+1]) : null
            });
        }
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        void UpdateItem(MetricItem? item)
        {
            if (item==null) return;
            if (item.Key.StartsWith("DASH.",StringComparison.Ordinal))
                item.TextValue=_ui==null ? "" : InfoService.Instance.GetValue(item.Key[5..]);
            else
                item.Value=ReadCached?.Invoke(item.Key);
        }
        foreach(var row in _previewRows)
        foreach(var column in row)
        {
            UpdateItem(column.Top);
            UpdateItem(column.Bottom);
        }
    }

    // The regular monitor publishes one coherent snapshot per tick on the UI thread.
    // Neither painting nor opening settings polls hardware or starts a second timer.
    private void ReadingsUpdated()
    {
        if(IsDisposed || Disposing || !Visible || WindowState==FormWindowState.Minimized) return;
        if(PreviewVisible)
        {
            RefreshPreview();
            InvalidatePreview();
        }
        if(_tab==1 && _sensorDetail)
            foreach(var row in _sensorRows) row.Invalidate();
    }

    private void InvalidatePreview()
    {
        int top = _previewAll ? 120 : 296;
        Invalidate(new Rectangle(0,Px(top*ScaleUi),Width,Px((450-top)*ScaleUi)));
    }

    private void DrawStripPreview(Graphics g)
    {
        if (_previewRows.Count==0) return;
        int top=_previewAll ? 124 : 302;
        int height=_previewAll ? 321 : 127;
        Box(g,new(25,top,613,height),13,Sheet,SoftLine);
        Label(g,T("任务栏预览","Taskbar preview"),42,top+22,195,14,Title,true);
        string kind=_ui==null ? T("示例数据","Sample readings") : T("最近读数","Latest readings");
        Label(g,$"{kind}    ·    {_draft.TaskbarFontScalePercent}%",242,top+22,378,12.5f,Muted,false,StringAlignment.Far);

        // Keep column widths consistent even on a partially filled last row.
        float scale=_draft.TaskbarFontScale;
        int pitch=(height-40)/_previewRows.Count;
        int h=Math.Min(Math.Min(72,pitch-8),(int)(578f/(_previewRows[0].Count*1.8f*scale)));
        int left=(W-DialStrip.Layout(_previewRows[0],h,578,scale))/2;
        for(int i=0;i<_previewRows.Count;i++)
        {
            var row=_previewRows[i];
            int width=DialStrip.Layout(row,h,578,scale);
            var saved=g.Save();
            try
            {
                g.TranslateTransform(left,top+38+i*pitch+(pitch-h)/2);
                DialStrip.Paint(g,row,new Size(width,h),scale,_draft.MemoryDisplayMode);
            }
            finally { g.Restore(saved); }
        }
    }
}
