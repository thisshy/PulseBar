using LiteMonitor.src.Core;
using static LiteMonitor.src.UI.PanelArt;
using static System.Drawing.StringAlignment;

namespace LiteMonitor.src.UI;

public sealed partial class SettingsForm
{
    private bool _orderHover;
    private int _drag=-1;
    private List<string> Ordered => _orderHover ? _hover : _slots;
    private void DrawOrder(Graphics g)
    {
        Label(g,_previewAll ? T("查看排列","Review order") : T("拖动调整位置","Drag to reorder"),25,97,197,18,Title,true);
        Label(g,T($"已选 {Ordered.Count} 项",$"{Ordered.Count} selected"),208,97,74,_zh ? 13 : 11,Muted);
        if (Ordered.Count==0)
        {
            Symbol(g,"dial",332,257,Ice);
            Label(g,T("先在对应页面勾选监控项","Choose metrics on the relevant tab first"),24,291,616,15,Muted,false,Center);
        }
        else if (PreviewVisible)
        {
            DrawStripPreview(g);
        }
        else if (Ordered.Count<=8)
        {
            Box(g,new(26,313,610,102),13,Sheet,SoftLine);
            Symbol(g,"align",54,343,Ice);
            Label(g,_orderHover ? T("浮窗按序显示","Popup reading order") : T("任务栏每列两项","Two readings per column"),77,343,530,14,Title,true);
            string caption=_orderHover?T("从左到右编号。浮窗展示时依次向下，内容较多时自动分栏。","Numbers run left to right. Long lists use two columns in the popup."):
                T("上、下两项共用一列。把卡片拖到目标位置即可交换。","Drag a tile onto another to swap positions. Each pair shares a column.");
            Label(g,caption,77,378,542,13,Muted);
        }
        string tip=_previewAll
            ? T("预览每行最多四列，按 Esc 返回排列","Preview wraps every four columns. Esc to return.")
            : T("选中卡片后按 Alt + 方向键交换","Use Alt + arrow keys to swap tiles");
        if (_orderHover) tip=T("CPU、GPU 各自成组，组内可换位，跨组整体移动","CPU and GPU stay grouped. Drag within or swap groups.");
        if (_drag>=0 && _hoverSlot>=0 && _hoverSlot!=_drag)
        {
            string from=Ordered[_drag], to=Ordered[_hoverSlot];
            bool blocks=_orderHover && MetricCatalog.HoverBlock(from)!=MetricCatalog.HoverBlock(to);
            string LabelFor(string key)=>blocks && MetricCatalog.HoverBlock(key)!=key ? MetricCatalog.HoverBlock(key) : NameOf(key);
            tip=LabelFor(from)+"   ⇄   "+LabelFor(to);
        }
        Label(g,tip,25,487,404,12.5f,_drag>=0?Ice:Muted);
    }

    private void BuildOrder()
    {
        _drag=-1;
        ActionButton(T("任务栏顺序","Taskbar order"),373,80,119,!_orderHover,()=>{ if (_orderHover){_orderHover=false;Build(false);} });
        ActionButton(T("浮窗顺序","Popup order"),507,80,126,_orderHover,()=>{ if (!_orderHover){_previewAll=false;_orderHover=true;Build(false);} });
        if (CanPreview && Ordered.Count>8)
        {
            string caption=_previewAll ? T("返回排列","Back") : T("预览","Preview");
            ActionButton(caption,282,80,82,_previewAll,()=>{
                _previewAll=!_previewAll;
                Build(false);
            });
        }
        if (PreviewVisible) BuildPreview();
        if (_previewAll) return;
        bool dense=Ordered.Count>16;
        int h=dense ? 36 : 69;
        for(int i=0;i<Ordered.Count;i++)
        {
            int slot=i;
            int col=_orderHover ? i%4 : (i/2)%4;
            int row=_orderHover ? i/4 : 2*(i/8)+i%2;
            var b=Add(NameOf(Ordered[i]),25+155*col,126+(dense ? 40 : 78)*row,148,h,
                (g,over)=>DrawSlot(g,slot,h,dense,over),()=>{});
            b.Cursor=Cursors.SizeAll;
            _cards.Add(b);
            b.MouseMove+=(_,e)=>{
                if(e.Button!=MouseButtons.Left) return;
                int next=FindSlot(b,e.Location);
                if(_drag==slot && next==_hoverSlot) return;
                _drag=slot; b.Invalidate();
                TargetSlot(next);
            };
            b.MouseUp+=(_,e)=>{
                if(e.Button!=MouseButtons.Left || b.IsDisposed) return;
                int target=FindSlot(b,e.Location);
                EndDrag(); b.Invalidate();
                if(target>=0 && target!=slot) Swap(slot,target);
            };
            b.MouseCaptureChanged+=(_,_)=>{ if (!b.Capture && _drag==slot) EndDrag(); };
        }
    }
    private void TargetSlot(int next)
    {
        if(_hoverSlot>=0 && _hoverSlot<_cards.Count) _cards[_hoverSlot].Invalidate();
        _hoverSlot=next;
        if(next>=0) _cards[next].Invalidate();
        Invalidate(new Rectangle(0,Px(459*ScaleUi),Px(440*ScaleUi),Px(57*ScaleUi)));
    }
    private void EndDrag()
    {
        if (_drag>=0 && _drag<_cards.Count) _cards[_drag].Invalidate();
        _drag=-1;
        TargetSlot(-1);
    }
    private int FindSlot(Control source,Point pt)
    {
        pt.Offset(source.Left,source.Top);
        return _cards.FindIndex(c=>c.Bounds.Contains(pt));
    }
    private void Swap(int a,int b)
    {
        var list=Ordered;
        var before=list.ToArray();
        if (_orderHover) MetricCatalog.SwapHover(list,a,b);
        else
        {
            (list[a],list[b])=(list[b],list[a]);
            _orderChanged=true;
        }
        MarkChanged();
        if (PreviewVisible)
        {
            BuildPreview();
            InvalidatePreview();
        }
        for(int i=0;i<list.Count;i++)
        {
            if (before[i]==list[i]) continue;
            var tile=_cards[i];
            tile.AccessibleName=NameOf(list[i]);
            tile.Pulse(250);
            tile.Invalidate();
        }
    }
    private void DrawSlot(Graphics g,int slot,int h,bool dense,bool over)
    {
        if (slot>=_cards.Count) return;
        var key=Ordered[slot];
        Color accent=Accent(key);
        bool target=_hoverSlot==slot && _drag!=slot;
        float t=_cards[slot].Phase;
        float fold=t<1 ? MathF.Sin(MathF.PI*t)*(.20f-.12f*t) : 0;
        bool lifted=target || _drag==slot;
        if(lifted || fold>0)
        {
            Box(g,new(6,4,139,h-5),8,Color.FromArgb(60,accent));
            Box(g,new(3,2,140,h-5),8,Surface,Color.FromArgb(90,accent));
            g.TranslateTransform(0,h*fold/2);
            g.ScaleTransform(.975f,1-fold);
        }
        var bounds=new RectangleF(1,1,146,h-(lifted?6:2));
        Box(g,bounds,9,Mix(Sheet,accent,target ? .22f : over ? .14f : .055f),target||over ? accent : Color.FromArgb(91,accent));
        if(!dense)
        {
            Symbol(g,key,21,20,accent);
            Label(g,(slot+1).ToString("00"),40,21,44,12,accent,false,Near,true);
        }
        Label(g,NameOf(key),12,dense ? 18 : h-21,112,dense ? 12.5f : 14,Title,true);
        using var brush=new SolidBrush(accent);
        for(int a=0;a<2;a++) for(int j=0;j<3;j++) g.FillEllipse(brush,125+5*a,(dense?11:14)+5*j,2.6f,2.6f);
        if(fold>0)
        {
            float half=h/2f,inset=fold*23;
            using var light=new SolidBrush(Color.FromArgb((int)(fold*182),Title));
            using var shadow=new SolidBrush(Color.FromArgb((int)(fold*302),Color.Black));
            g.FillPolygon(light,new PointF[]{new(6,2),new(141,2),new(145-inset,half),new(1+inset,half)});
            g.FillPolygon(shadow,new PointF[]{new(1+inset,half),new(145-inset,half),new(141,h-2),new(6,h-2)});
        }
        Motion.Shine(g,bounds,9,t,accent);
    }
}
