using static System.Drawing.StringAlignment;
using static LiteMonitor.src.UI.PanelArt;
using LiteMonitor.src.Core;

namespace LiteMonitor.src.UI;

public sealed partial class SettingsForm
{
    private const int PageSize = 32;
    private readonly List<Face> _results=new();
    private readonly List<string> _hover=new();
    private TextBox? _search;
    private int _filter, _offset, _found;
    private string _query="";
    private bool _sensorDetail;
    private bool Picking => _picking>=0 || _tab==3;
    private bool EditingHover => _tab==3;

    private void ClearSearch()
    {
        _query="";
        _filter=0;
        _offset=0;
    }

    private void DrawPicker(Graphics g)
    {
        string headline=EditingHover ? T("悬停浮窗","Hover details") :
            T($"替换 · {NameOf(_slots[_picking])}",$"Replace · {NameOf(_slots[_picking])}");
        Label(g,headline,25,92,204,18,Title,true);
        string counter=EditingHover ? T($"已选 {_hover.Count} 项",$"{_hover.Count} selected") :
            T($"共 {_found} 项",$"{_found} metrics");
        Label(g,counter,230,93,108,13,Ice,false,Far);
        Box(g,new(363,77,275,31),8,Bar,Edge);
        using var pen=new Pen(Muted,1.5f);
        g.DrawEllipse(pen,376,86,10,10);
        g.DrawLine(pen,385,95,390,100);
        Label(g,T("搜索","Find"),395,92,39,12,Muted);
        if (_found==0)
            Label(g,T("未找到匹配的监控项","No matching metrics"),24,290,616,15,Muted,false,Center);
        if (!EditingHover)
            Label(g,T("选中已有项可交换位置，缺少硬件读数时显示 —","Pick to swap · — means no sensor reading"),
                26,487,400,13,Muted);
        else if (_hover.Count==0)
            Label(g,T("请至少选一项","Select an item"),321,487,113,12,Amber,false,Far);
    }

    private void BuildPicker()
    {
        _results.Clear();
        float s=ScaleUi;
        _search=new TextBox {
            AccessibleName=T("搜索监控项","Search metrics"), Text=_query,
            PlaceholderText=T("名称或缩写","Name or key"),
            BorderStyle=BorderStyle.None,BackColor=Bar,ForeColor=Title,
            Font=new Font("Microsoft YaHei UI",13*s,GraphicsUnit.Pixel),
            Width=Px(159*s), Left=Px(433*s), TabIndex=Controls.Count
        };
        _search.Top=Px(92*s)-_search.PreferredHeight/2;
        _search.TextChanged+=(_,_)=>{
            _query=_search.Text;
            _offset=0;
            RefreshResults();
        };
        _search.KeyDown+=(_,e)=>{
            if (e.KeyCode==Keys.Enter && _results.Count>0)
            {
                e.SuppressKeyPress=true;
                _results[0].PerformClick();
            }
        };
        Controls.Add(_search);
        Add(T("清除搜索","Clear search"),603,79,29,27,(g,over)=>{
            g.Clear(Bar);
            Symbol(g,"close",14,13,over ? Ice : Muted);
        },()=>{ _filter=0; _search.Clear(); _offset=0; RefreshResults(); _search.Focus(); });

        string[] labels=_zh ? ["全部","CPU","GPU","硬件","磁盘与网络","电池","系统"] :
            ["All","CPU","GPU","Hardware","Disk & net","Battery","System"];
        int[] edges=[25,99,175,251,343,469,550,642];
        for (int i=0;i<labels.Length;i++)
        {
            int index=i, width=edges[i+1]-edges[i]-5;
            Add(labels[i],edges[i],118,width,27,(g,over)=>{
                bool active=_filter==index;
                Box(g,new(0,0,width,27),7,active ? Selected : over ? Edge : Bar);
                Label(g,labels[index],0,13,width,12.5f,active ? Title : Muted,active,Center);
            },()=>{ _filter=index; _offset=0; RefreshResults(); });
        }

        if (EditingHover)
        {
            ActionButton(T("默认十项","Defaults"),16,471,99,false,()=>SetHover(MetricCatalog.DefaultHover));
            ActionButton(T("同任务栏","Taskbar"),116,471,94,false,()=>SetHover(_slots));
            ActionButton(T("全选","All"),210,471,56,false,()=>SetHover(MetricCatalog.All));
            ActionButton(T("清空","Clear"),268,471,56,false,()=>SetHover([]));
        }
        RefreshResults();
    }

    private void RefreshResults()
    {
        SuspendLayout();
        foreach (var face in _results) face.Dispose();
        _results.Clear();
        string query=_query.Trim().Replace(" ","");
        var keys=MetricCatalog.All.Where(k=>(_filter==0 || _filter==MetricCatalog.Group(k))
            && MetricCatalog.Search(k,NameOf(k),query)).ToArray();
        _found=keys.Length;
        for (int i=0;i<Math.Min(PageSize,keys.Length-_offset);i++)
        {
            string key=keys[_offset+i];
            var color=Accent(key);
            int slot=Array.IndexOf(_slots,key);
            var b=Add(NameOf(key),25+155*(i%4),155+37*(i/4),148,33,(g,over)=>{
                bool on=EditingHover ? _hover.Contains(key) : slot>=0;
                bool current=!EditingHover && slot==_picking;
                Box(g,new(1,1,146,31),7,Color.FromArgb(current?58:on?30:over?24:9,color),
                    over || current ? color : Color.FromArgb(on ? 95 : 36,color));
                using var dot=new SolidBrush(color);
                g.FillEllipse(dot,10,14,5,5);
                Label(g,NameOf(key),22,16,101,13.5f,on ? Title : Muted,on);
                if (on)
                {
                    using var p=new Pen(color,1.8f);
                    g.DrawLines(p,new Point[] {new(125,16),new(129,20),new(137,12)});
                }
            },()=>{
                if (EditingHover) ToggleHover(key);
                else SelectMetric(_picking,key);
            });
            b.AccessibleDescription=key;
            if (EditingHover) b.AccessibleRole=AccessibleRole.CheckButton;
            _results.Add(b);
        }
        if (_found>PageSize)
        {
            int page=_offset/PageSize+1, total=(_found+PageSize-1)/PageSize;
            _results.Add(Add(T("下一页","Next"),356,471,80,32,(g,over)=>
                Label(g,$"{page}/{total}  ›",0,16,80,14,over ? Title : Ice,true,Center),
                ()=>{ _offset=page==total ? 0 : page*PageSize; RefreshResults(); }));
        }
        ResumeLayout();
        Invalidate(true);
    }

    private void SetHover(IEnumerable<string> keys)
    {
        _hover.Clear();
        _hover.AddRange(keys);
        Invalidate(true);
    }

    private void ToggleHover(string key)
    {
        if (!_hover.Remove(key))
        {
            if (key=="DASH.Uptime") _hover.Insert(0,key);
            else _hover.Add(key);
        }
        Invalidate(true);
    }
}
