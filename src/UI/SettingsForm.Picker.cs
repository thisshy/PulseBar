using static System.Drawing.StringAlignment;
using static LiteMonitor.src.UI.PanelArt;
using LiteMonitor.src.Core;

namespace LiteMonitor.src.UI;

public sealed partial class SettingsForm
{
    private readonly List<Face> _results=new();
    private readonly List<Face> _filters=new();
    private readonly List<string> _hover=new();
    private readonly List<string> _matches=new();
    private TextBox? _search;
    private Face? _copy, _clear, _nothing, _selectGroup, _clearGroup;
    private bool Scoped => _filter!=0 || !string.IsNullOrWhiteSpace(_query);
    private string GroupAction(bool select) => select
        ? (Scoped ? T("全选结果","Select shown") : T("全选","Select all"))
        : (Scoped ? T("清空结果","Clear shown") : T("清空","Clear"));
    private void ChangeGroup(bool select)
    {
        if (_matches.Count==0) return;
        if (!Scoped) { SetSelection(select ? MetricCatalog.All : []); return; }
        var keys=select ? SelectedItems.Union(_matches) : SelectedItems.Except(_matches);
        SetSelection(keys);
    }
    private int _filter;
    private string _query="";
    private bool _sensorDetail;
    private bool Picking => _tab is 0 or 3;
    private List<string> SelectedItems => EditingHover ? _hover : _slots;
    private bool EditingHover => _tab==3;
    private readonly Dictionary<int,(string Query,int Filter)> _searchState=new();
    private string CopyName => EditingHover ? T("同任务栏","From bar") : T("同浮窗","From popup");

    private void DrawPicker(Graphics g)
    {
        string headline=EditingHover ? T("悬停浮窗","Hover details") : T("任务栏监控项","Taskbar metrics");
        Label(g,headline,25,92,Scoped?140:194,Scoped&&!_zh?15:18,Title,true);
        int count=SelectedItems.Count;
        Color accent=EditingHover ? Mint : Ice;
        int matched=Scoped ? _matches.Count(SelectedItems.Contains) : count;
        string total=count==0 ? T("已关闭","Off") : T($"已选 {count} / {MetricCatalog.All.Length}",$"{count} / {MetricCatalog.All.Length} selected");
        int left=Scoped?166:231, width=336-left;
        string label=Scoped ? T($"总计 {count}    ·    结果 {matched} / {_matches.Count}",$"{count} total  ·  {matched}/{_matches.Count} shown") : total;
        Box(g,new(left,80,width,25),12,Color.FromArgb(22,accent));
        Label(g,label,left,92,width,12.4f,accent,false,Center);
        Box(g,new(356,76,282,33),9,Bar,_search?.Focused==true ? Ice : Edge);
        using var pen=new Pen(Muted,1.55f);
        g.DrawEllipse(pen,369,86,11,11);
        g.DrawLine(pen,378,95,383,100);
        Label(g,T("搜索","Find"),392,92,46,12.5f,Muted);

    }

    private void BuildPicker()
    {
        float s=ScaleUi;
        _search=new TextBox {
            AccessibleName=T("搜索监控项","Search metrics"),
            PlaceholderText=T("名称或缩写  Ctrl + F","Find a metric   Ctrl + F"),
            BorderStyle=BorderStyle.None,BackColor=Bar,ForeColor=Title,
            Font=new Font("Microsoft YaHei UI",13*s,GraphicsUnit.Pixel),
            Width=Px(159*s), Left=Px(435*s), TabIndex=Controls.Count
        };
        _search.Top=Px(92*s)-_search.PreferredHeight/2;
        _search.GotFocus+=(_,_)=>Invalidate(HeaderBounds);
        _search.LostFocus+=(_,_)=>Invalidate(HeaderBounds);
        _search.TextChanged+=(_,_)=>{ _query=_search.Text; RefreshResults(); };
        _search.KeyDown+=(_,e)=>{
            if (_matches.Count==0) return;
            if (e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true; _results[0].PerformClick(); }
            if (e.KeyCode==Keys.Down) { e.SuppressKeyPress=true; _results[0].Focus(); }
        };
        Controls.Add(_search);
        _clear=Add(T("清除搜索","Clear search"),603,79,29,27,(g,over)=>{
            g.Clear(Bar);
            if (_query.Length>0 || _filter!=0) Symbol(g,"close",14,13,over ? Ice : Muted);
        },()=>{ _filter=0; if (_query.Length==0) RefreshResults(); else _search.Clear(); _search.Focus(); });

        string[] labels=_zh ? ["全部","CPU","GPU","硬件","磁盘与网络","电池","系统"] :
            ["All","CPU","GPU","Hardware","Disk & net","Battery","System"];
        int[] edges=[25,99,175,251,343,469,550,642];
        for (int i=0;i<labels.Length;i++)
        {
            int index=i, width=edges[i+1]-edges[i]-5;
            _filters.Add(Add(labels[i],edges[i],118,width,27,(g,over)=>{
                bool active=_filter==index;
                Box(g,new(.5f,.5f,width-1,26),7,active ? Selected : over ? Raised : Sheet,
                    active ? Color.FromArgb(132,Ice) : SoftLine);
                Label(g,labels[index],0,13,width,12.5f,active ? Title : Muted,active,Center);
            },()=>{ if (_filter==index) return; _filter=index; RefreshResults(); }));
        }

        // Keep the grid stable while filtering. Only the binding of each cell changes.
        for (int i=0;i<MetricCatalog.All.Length;i++)
        {
            int n=i;
            var tile=Add("",25+155*(n%4),155+37*(n/4),148,33,
                (g,over)=>DrawTile(g,n,over),()=>{ if(n<_matches.Count) ToggleSelection(_matches[n]); });
            tile.AccessibleRole=AccessibleRole.CheckButton;
            _results.Add(tile);
        }
        _nothing=Add(T("清除筛选","Reset filters"),65,224,534,128,(g,over)=>{
            Box(g,new(1,1,532,126),12,Sheet,over ? Ice : Edge);
            Symbol(g,"search",267,28,Ice);
            Label(g,T("没有匹配的监控项","No matching metrics"),12,62,510,16,Title,true,Center);
            Label(g,T("点击此处清除筛选","Click to reset filters"),12,94,510,13,Ice,false,Center);
        },()=>_clear.PerformClick());
        _nothing.Visible=false;
        ActionButton(T("恢复默认","Defaults"),15,471,87,false,()=>SetSelection(EditingHover ? MetricCatalog.DefaultHover : DialStrip.Keys));
        _copy=Add(CopyName,105,471,94,32,(g,over)=>DrawAction(g,CopyName,94,false,over),()=>SetSelection(EditingHover ? _slots : _hover));
        Face ForMatches(bool select,int x,int width) =>
            Add(GroupAction(select),x,471,width,32,(g,over)=>{
                var caption=GroupAction(select);
                if(!Scoped){ DrawAction(g,caption,width,false,over);return; }
                var tint=select?Ice:Coral;
                bool active=_matches.Count>0;
                Box(g,new(1,1,width-2,30),8,active?Mix(Surface,tint,over ? .19f : .08f):Surface);
                Label(g,caption,0,16,width,_zh?12.8f:11.6f,active?tint:Muted,false,Center);
            },()=>ChangeGroup(select));
        _selectGroup=ForMatches(true,203,83);
        _clearGroup=ForMatches(false,289,79);
        ActionButton(T("调整排列","Order"),369,471,76,false,()=>{ _orderHover=EditingHover; SwitchPage("Order"); });
        RestorePicker();
    }

    private void RestorePicker()
    {
        var state=_searchState.GetValueOrDefault(_tab);
        _filter=state.Filter;
        _query=state.Query??"";
        _copy!.AccessibleName=CopyName;
        _copy.Invalidate();
        if (_search!.Text!=_query) _search.Text=_query;
        else RefreshResults();
    }

    private void DrawTile(Graphics g,int n,bool over)
    {
        if (n>=_matches.Count) return;
        string key=_matches[n];
        var tint=Accent(key);
        float phase=_results[n].Phase;
        bool on=SelectedItems.Contains(key);
        Box(g,new(1,1,146,31),8,Mix(Sheet,tint,on ? .13f : .012f),over ? tint : on ? Color.FromArgb(136,tint) : Edge);
        using var dot=new SolidBrush(on ? tint : Color.FromArgb(157,tint));
        g.FillEllipse(dot,10,14,5,5);
        Label(g,_results[n].AccessibleName??"",22,16,101,13.4f,on ? Title : Muted,on);
        if (!on)
        {
            if(phase<1)
            {
                using var dust=new SolidBrush(Color.FromArgb((int)(225*(1-phase)),tint));
                for(int j=0;j<8;j++)
                {
                    float a=j*MathF.PI/4+phase*.45f;
                    float r=4+phase*(j%2==0 ? 12 : 8);
                    float d=3-phase*1.8f;
                    g.FillEllipse(dust,128+r*MathF.Cos(a),15+r*.83f*MathF.Sin(a),d,d);
                }
            }
            return;
        }
        Motion.Shine(g,new(1,1,146,31),8,phase,tint);
        float spring=phase>=1 ? 1 : 1-.45f*MathF.Exp(-5*phase)*MathF.Cos(10*phase);
        var state=g.Save();
        g.TranslateTransform(129.5f,16.5f);
        g.ScaleTransform(spring,spring);
        g.TranslateTransform(-129.5f,-16.5f);
        g.FillEllipse(dot,122,9,15,15);
        using var p=new Pen(Surface,1.65f) { StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round };
        g.DrawLines(p,new PointF[] {new(126,16),new(128.5f,18.5f),new(133,14)});
        g.Restore(state);
    }

    private Rectangle HeaderBounds => new(0,Px(66*ScaleUi),Width,Px(49*ScaleUi));

    private void RefreshResults()
    {
        string query=_query.Trim().Replace(" ","");
        _matches.Clear();
        foreach (var key in MetricCatalog.All)
            if ((_filter==0 || _filter==MetricCatalog.Group(key)) &&
                (query.Length==0 || MetricCatalog.Search(key,NameOf(key),query))) _matches.Add(key);
        SuspendLayout();
        try
        {
            for (int i=0;i<_results.Count;i++)
            {
                var tile=_results[i];
                if (i>=_matches.Count)
                {
                    if(tile.AccessibleDescription==null) continue;
                    tile.Bind(false);
                    tile.AccessibleName=tile.AccessibleDescription=null;
                    continue;
                }
                string key=_matches[i];
                if (tile.AccessibleDescription!=key)
                {
                    tile.AccessibleDescription=key;
                    tile.AccessibleName=NameOf(key);
                }
                tile.CheckedState=SelectedItems.Contains(key);
                tile.Bind(true);
                tile.Invalidate();
            }
            _nothing!.Visible=_matches.Count==0;
            if (_matches.Count==0) Controls.SetChildIndex(_nothing,_tabs.Count+2);
            _selectGroup!.AccessibleName=GroupAction(true);
            _clearGroup!.AccessibleName=GroupAction(false);
            _selectGroup.Enabled=_clearGroup.Enabled=_matches.Count>0;
            _selectGroup.Invalidate();
            _clearGroup.Invalidate();
            _clear!.Enabled=_query.Length>0 || _filter!=0;
            _clear.Invalidate();
            for(int i=0;i<_filters.Count;i++)
            {
                _filters[i].CheckedState=i==_filter;
                _filters[i].Invalidate();
            }
        }
        finally { ResumeLayout(false); }
        Invalidate(new Rectangle(0,Px(68*ScaleUi),Width,Px(389*ScaleUi)));
    }

    private void SetSelection(IEnumerable<string> keys)
    {
        var next=keys.ToList();
        if (SelectedItems.SequenceEqual(next) && (!EditingHover || _draft.TaskbarHoverShowAll==(next.Count>0))) return;
        SelectedItems.Clear();
        SelectedItems.AddRange(next);
        ChangedSelection();
    }

    private void ToggleSelection(string key)
    {
        if (!SelectedItems.Remove(key)) SelectedItems.Add(key);
        ChangedSelection(true);
    }

    private void ChangedSelection(bool single=false)
    {
        if (!EditingHover) _orderChanged=true;
        else
        {
            var grouped=MetricCatalog.NormalizeHover(_hover);
            _hover.Clear();
            _hover.AddRange(grouped);
            _draft.TaskbarHoverShowAll=_hover.Count>0;
        }
        MarkChanged();
        for (int i=0;i<_matches.Count;i++)
        {
            var cell=_results[i];
            bool value=SelectedItems.Contains(_matches[i]);
            if (value==cell.CheckedState) continue;
            if(single) cell.Pulse(value ? 255 : 225);
            cell.CheckedState=value;
            cell.Invalidate();
        }
        Invalidate(HeaderBounds);

    }
}
