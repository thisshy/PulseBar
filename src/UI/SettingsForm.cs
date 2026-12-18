using LiteMonitor.src.Core;
using LiteMonitor.src.Core.Actions;
using LiteMonitor.src.SystemServices;
using static System.Drawing.StringAlignment;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI;

public sealed class SettingsForm : Form
{
    private const int W = 664, H = 520;
    private static readonly Color Bar = Color.FromArgb(33,43,64);
    private static readonly Color Selected = Color.FromArgb(51,76,109);
    private static readonly string[] Options = DialStrip.Options;
    private static readonly string[] ZhNames = ["CPU 温度","CPU 功耗","GPU 使用率","GPU 功耗","内存占用","磁盘温度",
        "上传速度","下载速度","CPU 使用率","CPU 频率","GPU 温度","显存占用"];
    private static readonly string[] EnNames = ["CPU temp","CPU power","GPU usage","GPU power","Memory","Disk temp",
        "Upload","Download","CPU usage","CPU clock","GPU temp","VRAM"];
    private readonly Settings _live, _draft;
    private readonly UIController? _ui;
    private readonly MainForm _main;
    private readonly bool _zh;
    private readonly List<Face> _cards = new();
    private readonly string[] _slots;
    private int _tab, _picking = -1, _hoverSlot = -1;
    private bool _orderChanged;
    private Point? _move;
    private float ScaleUi => ClientSize.Width/(float)W;
    private string T(string zh, string en) => _zh ? zh : en;
    private string NameOf(string key)
    {
        int i=Array.IndexOf(Options,key);
        return i<0 ? key : (_zh ? ZhNames : EnNames)[i];
    }
    private static int Px(float n) => (int)Math.Round(n);

    // Keep native button focus, keyboard handling, accessibility and mouse capture.
    private sealed class Face : Button
    {
        internal required Action<Graphics,bool> Draw { get; init; }
        internal required Size LogicalSize { get; init; }
        private bool _over;
        internal Face()
        {
            FlatStyle = FlatStyle.Flat;
            BackColor = Surface;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _over = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _over = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Surface);
            int w = LogicalSize.Width, h = LogicalSize.Height;
            Prepare(g,Size,w,h);
            Draw(g,_over);
            if (Focused && ShowFocusCues) Box(g,new(1,1,w-2,h-2),7,Color.Transparent,Ice);
        }
    }

    public SettingsForm(Settings cfg, UIController? ui, MainForm mainForm)
    {
        _live = cfg; _draft = cfg.DeepClone(); _ui = ui; _main = mainForm;
        _zh = cfg.Language.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        var current = cfg.MonitorItems.Where(i=>i.VisibleInTaskbar).OrderBy(i=>i.TaskbarSortIndex).Select(i=>i.Key).ToArray();
        _slots = current.Length==8 && current.All(Options.Contains) ? current : DialStrip.Keys.ToArray();
        Text = T("PulseBar 设置","PulseBar settings");
        Icon = Properties.Resources.AppIcon;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Surface;
        DoubleBuffered = true;
        Fit(DeviceDpi,Screen.FromPoint(Cursor.Position).WorkingArea);
        DpiChanged += (_,e) => Fit(e.DeviceDpiNew,Screen.FromRectangle(e.SuggestedRectangle).WorkingArea);
    }

    internal void Fit(int dpi,Rectangle area)
    {
        float scale = Math.Min(dpi/96f, Math.Min((area.Width-32f)/W,(area.Height-32f)/H));
        ClientSize = new Size(Px(W*scale),Px(H*scale));
        Corners(this,18*scale);
        Build();
    }

    public void SwitchPage(string key)
    {
        _tab = key switch { "Sensors" => 1, "Appearance" => 2, _ => 0 };
        _picking = -1;
        Build();
    }

    private Face Add(string name, int x, int y, int w, int h, Action<Graphics,bool> draw, Action click)
    {
        float s = ScaleUi;
        var b = new Face { AccessibleName=name, LogicalSize=new(w,h), Draw=draw,
            Bounds=new(Px(x*s),Px(y*s),Px(w*s),Px(h*s)), TabIndex=Controls.Count };
        b.Click += (_,_) => click();
        Controls.Add(b);
        return b;
    }

    private void Build()
    {
        SuspendLayout();
        _cards.Clear();
        while (Controls.Count>0) Controls[0].Dispose();
        string[] titles = [T("显示","Display"),T("传感器","Sensors"),T("外观","Style")];
        for (int i=0; i<3; i++)
        {
            int index = i;
            Add(titles[i],342+83*i,18,83,32,(g,over)=>{
                bool active = index == _tab;
                g.Clear(Bar);
                if (active || over) Box(g,new(3,3,77,26),6,active ? Selected : Edge);
                Label(g,titles[index],0,16,83,13,active?Title:Muted,active,Center);
            },()=>{ _tab=index; _picking=-1; Build(); });
        }
        Add(T("关闭","Close"),612,18,32,32,(g,over)=>{
            if (over) Box(g,new(1,1,30,30),7,Color.FromArgb(142,58,74));
            Symbol(g,"close",16,16,over ? Title : Muted);
        },Close);
        if (_picking>=0) BuildChoices();
        else if (_tab==0) BuildDisplay();
        else if (_tab==1) BuildSensors();
        else BuildStyle();

        if (_picking<0)
        {
            if (_tab==0) ActionButton(T("恢复默认排列","Reset layout"),23,471,126,false,()=>{
                DialStrip.Keys.CopyTo(_slots,0); _orderChanged=true; Build();
            });
            ActionButton(T("取消","Cancel"),446,471,82,false,Close);
            ActionButton(T("保存","Save"),540,471,98,true,SaveAndClose);
        }
        else ActionButton(T("返回","Back"),540,471,98,false,()=>{ _picking=-1; Build(); });
        ResumeLayout();
        Invalidate(true);
    }

    private void ActionButton(string caption,int x,int y,int width,bool primary,Action click) =>
        Add(caption,x,y,width,32,(g,over)=>{
            if (primary || over) Box(g,new(0,0,width,32),8,primary ? (over ? Color.LightCyan : Ice) : Bar);
            Label(g,caption,0,16,width,14,primary ? Surface : Muted,primary,Center);
        },click);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        Prepare(g,ClientSize,W,H);
        Box(g,new(.5f,.5f,W-1,H-1),18,Surface,Edge);
        using (var logo=Properties.Resources.AppIcon.ToBitmap()) g.DrawImage(logo,22,18,32,32);
        Label(g,"PulseBar",63,34,104,20,Title,true,Near,true);
        Label(g,T("设置","Settings"),170,35,90,14,Muted);
        Box(g,new(337,18,259,32),8,Bar);
        using var pen=new Pen(Color.FromArgb(42,54,75));
        g.DrawLine(pen,24,66,640,66);
        g.DrawLine(pen,24,457,640,457);
        if (_picking<0 && _tab==0)
            foreach (int y in new[]{331,388}) g.DrawLine(pen,24,y,640,y);
        if (_picking>=0)
        {
            Label(g,T("选择监控项","Choose metric"),25,99,240,21,Title,true);
            Label(g,T("选择已显示的项目可交换位置","Choose a visible metric to swap positions"),235,100,402,13,Muted,false,Far);
            return;
        }
        string heading = _tab switch { 1=>T("硬件来源","Hardware sources"), 2=>T("任务栏与浮窗","Taskbar and popup"), _=>T("监控项目","Metrics") };
        Label(g,heading,25,97,285,21,Title,true);
        if (_tab==0)
        {
            Box(g,new(126,85,74,24),12,Bar);
            Label(g,T("已选 8 项","8 selected"),126,97,74,12,Muted,false,Center);
            Label(g,T("单击替换 · 拖动交换位置","Click to replace · Drag to swap"),259,98,378,13,Muted,false,Far);
        }
        else Label(g,T("仅此设备","This device"),458,97,180,13,Muted,false,Far);
    }

    private void BuildDisplay()
    {
        for (int i=0;i<8;i++)
        {
            int slot=i;
            var b=Card(_slots[i],i/2,i%2,slot,()=>{ _picking=slot; Build(); });
            _cards.Add(b);
            b.MouseMove += (_,e)=>{
                if (e.Button!=MouseButtons.Left) return;
                int next=FindSlot(b,e.Location);
                if (next==_hoverSlot) return;
                _hoverSlot=next;
                foreach (var c in _cards) c.Invalidate();
            };
            b.MouseUp += (_,e)=>{
                if (e.Button!=MouseButtons.Left || b.IsDisposed) return;
                int target=FindSlot(b,e.Location);
                _hoverSlot=-1;
                if (target>=0 && target!=slot) SelectMetric(slot,_slots[target]);
                else foreach (var c in _cards) c.Invalidate();
            };
        }
        Segments(303,"time",T("刷新间隔","Refresh interval"),["0.5 "+T("秒","s"),"1 "+T("秒","s"),"2 "+T("秒","s")],
            [500,1000,2000],()=>_draft.RefreshMs,v=>_draft.RefreshMs=v);
        Toggle(360,"start",T("开机启动","Run at sign-in"),"",()=>_draft.AutoStart,v=>_draft.AutoStart=v);
        Fallback(417);
    }

    private int FindSlot(Control source,Point pt) =>
        _cards.FindIndex(c=>c.Bounds.Contains(PointToClient(source.PointToScreen(pt))));

    private Face Card(string key,int col,int row,int slot,Action click)
    {
        bool choice=slot<0;
        var tint=Accent(key);
        return Add(NameOf(key),25+155*col,128+(choice?101:76)*row,148,choice?89:69,(g,over)=>{
            bool selected=choice ? _slots[_picking]==key : _hoverSlot==slot;
            int height=choice?89:69;
            Box(g,new(1,1,146,height-2),10,Color.FromArgb(selected?53:over?37:17,tint),
                selected || over ? tint : Color.FromArgb(61,tint));
            Symbol(g,key,21,21,tint);
            if (!choice)
            {
                using var brush=new SolidBrush(Color.FromArgb(170,tint));
                for (int i=0;i<2;i++) for (int j=0;j<3;j++) g.FillEllipse(brush,124+5*i,14+5*j,2.6f,2.6f);
            }
            else if (_slots.Contains(key))
                Label(g,T("已选","In use"),68,21,66,12,tint,false,Far);
            Label(g,NameOf(key),13,height-21,125,15,Title,true);
        },click);
    }

    private void BuildChoices()
    {
        for (int i=0;i<Options.Length;i++)
        {
            string key=Options[i];
            Card(key,i%4,i/4,-1,()=>SelectMetric(_picking,key));
        }
    }

    private void SelectMetric(int index,string key)
    {
        int existing=Array.IndexOf(_slots,key);
        if (existing>=0) _slots[existing]=_slots[index];
        _slots[index]=key;
        _orderChanged=true;
        _picking=-1;
        Build();
    }

    private void BuildSensors()
    {
        Source(153,"gpu",T("显卡","Graphics"),()=>_draft.PreferredGpu,s=>_draft.PreferredGpu=s,
            ()=>HardwareMonitor.ListAllGpuOptions().Select(o=>(o.Label,o.Value)));
        Source(222,"DISK.Temp",T("磁盘","Disk"),()=>_draft.PreferredDisk,s=>_draft.PreferredDisk=s,
            ()=>HardwareScanner.ListAllDisks(HardwareMonitor.Instance!.ComputerInstance).Select(s=>(s,s)));
        Source(291,"NET.Up",T("网卡","Network"),()=>_draft.PreferredNetwork,s=>_draft.PreferredNetwork=s,
            ()=>HardwareScanner.ListAllNetworks(HardwareMonitor.Instance!.ComputerInstance).Select(s=>(s,s)));
        Fallback(376);
    }

    private void BuildStyle()
    {
        Toggle(151,"dial",T("任务栏仪表环","Taskbar dials"),T("双行布局 · 成对的温度或使用率与功耗显示圆环","Pair temperature or usage with power in two rows"),
            ()=>_draft.EnableDialStrip,v=>{ _draft.EnableDialStrip=v; if(v) _draft.TaskbarSingleLine=false; });
        Segments(215,"MEM.Load",T("内存显示","Memory"),[T("容量","Size"),T("百分比","Percent")],
            [1,0],()=>_draft.MemoryDisplayMode,v=>_draft.MemoryDisplayMode=v);
        Toggle(280,"eye",T("悬停显示详情","Hover details"),T("鼠标移至任务栏面板时显示实时读数","Show live readings over the taskbar"),
            ()=>_draft.TaskbarHoverShowAll,v=>_draft.TaskbarHoverShowAll=v);
        Segments(344,"time",T("浮窗大小","Popup size"),["85%","100%","115%"],
            [85,100,115],()=>_draft.HoverScalePercent,v=>_draft.HoverScalePercent=v);
        Toggle(408,"NET.Up",T("任务栏靠左","Align left"),"",()=>_draft.TaskbarAlignLeft,v=>_draft.TaskbarAlignLeft=v);
    }

    private void Fallback(int y) => Toggle(y,"gpu",T("核显补充读取","Integrated GPU fallback"),
        T("仅此设备 · 标准传感器缺少读数时启用，≈ 表示估算","This device only · ≈ marks estimated power"),
        ()=>_draft.UseIntegratedGpuFallback,v=>_draft.UseIntegratedGpuFallback=v);

    private static void Row(Graphics g,string icon,string name,string hint,bool over)
    {
        if (over) Box(g,new(0,1,616,53),8,Color.FromArgb(28,36,53));
        Symbol(g,icon,17,27,icon=="gpu" ? Lilac : Ice);
        Label(g,name,42,hint.Length==0?27:17,350,15,Title,true);
        if (hint.Length>0) Label(g,hint,42,38,485,12,Muted);

    }

    private void Toggle(int y,string icon,string name,string hint,Func<bool> get,Action<bool> set)
    {
        var face=Add(name,24,y-27,616,55,(g,over)=>{
            Row(g,icon,name,hint,over);
            bool on=get();
            Box(g,new(570,17,38,20),10,on ? icon=="gpu" ? Lilac : Ice : Edge);
            using var knob=new SolidBrush(on ? Surface : Muted);
            g.FillEllipse(knob,on?590:573,20,14,14);
        },()=>{ set(!get()); Invalidate(true); });
        face.AccessibleRole=AccessibleRole.CheckButton;
        face.AccessibleDescription=hint;
    }

    private void Segments(int y,string icon,string name,string[] names,int[] values,Func<int> get,Action<int> set)
    {
        var label=Add(name,24,y-27,416,55,(g,_)=>Row(g,icon,name,"",false),()=>{});
        label.TabStop=false;
        label.Cursor=Cursors.Default;
        label.Enabled=false;
        int width=192/names.Length;
        for (int i=0;i<names.Length;i++)
        {
            int index=i;
            Add(name+" "+names[index],440+i*width,y-16,width,32,(g,over)=>{
                bool active=get()==values[index];
                Box(g,new(0,0,width,32),6,active ? Selected : over ? Edge : Bar);
                Label(g,names[index],0,16,width,13,active ? Title : Muted,active,Center);
            },()=>{ set(values[index]); Invalidate(true); });
        }
    }

    private void Source(int y,string icon,string name,Func<string> get,Action<string> set,
        Func<IEnumerable<(string label,string value)>> list)
    {
        Face face=null!;
        string automatic=T("自动选择","Automatic");
        string selected=string.IsNullOrEmpty(get()) ? automatic : get();
        face=Add(name,24,y-27,616,55,(g,over)=>{
            Row(g,icon,name,"",over);
            Label(g,selected,182,27,395,14,Muted,false,Far);
            using var p=new Pen(Muted,1.5f);
            g.DrawLines(p,new Point[]{new(593,25),new(598,30),new(603,25)});
        },async ()=>{
            face.Enabled=false;
            (string label,string value)[] choices;
            try { choices=await Task.Run(()=>list().ToArray()); }
            catch (Exception ex)
            {
                if (!face.IsDisposed) MessageBox.Show(this,ex.Message,Text);
                return;
            }
            finally { if (!face.IsDisposed) face.Enabled=true; }
            if (face.IsDisposed || !Visible) return;
            var menu=new ContextMenuStrip { BackColor=Bar, ForeColor=Title, ShowImageMargin=false, ShowCheckMargin=true };
            menu.Closed+=(_,_)=>{ if (!IsDisposed && IsHandleCreated) BeginInvoke(menu.Dispose); else menu.Dispose(); };
            foreach (var item in choices.Prepend((label:automatic,value:"")))
            {
                var option=new ToolStripMenuItem(item.label){ Checked=item.value==get(), ForeColor=Title, BackColor=Bar };
                option.Click+=(_,_)=>{ selected=item.label; set(item.value); face.Invalidate(); };
                menu.Items.Add(option);
            }
            menu.Show(face,new Point(face.Width,face.Height),ToolStripDropDownDirection.BelowLeft);
        });
    }

    internal void CommitDraft()
    {
        if (_orderChanged)
        {
            foreach (var item in _live.MonitorItems)
            {
                int i=Array.IndexOf(_slots,item.Key);
                item.VisibleInTaskbar=i>=0;
                if (i>=0) item.TaskbarSortIndex=i+1;
            }
            _draft.TaskbarSingleLine=false;
        }
        _live.AutoStart=_draft.AutoStart;
        _live.RefreshMs=_draft.RefreshMs;
        _live.UseIntegratedGpuFallback=_draft.UseIntegratedGpuFallback;
        _live.EnableDialStrip=_draft.EnableDialStrip;
        _live.TaskbarSingleLine=_draft.TaskbarSingleLine;
        _live.MemoryDisplayMode=_draft.MemoryDisplayMode;
        _live.TaskbarHoverShowAll=_draft.TaskbarHoverShowAll;
        _live.HoverScalePercent=_draft.HoverScalePercent;
        _live.TaskbarAlignLeft=_draft.TaskbarAlignLeft;
        _live.PreferredGpu=_draft.PreferredGpu;
        _live.PreferredDisk=_draft.PreferredDisk;
        _live.PreferredNetwork=_draft.PreferredNetwork;
    }

    private void SaveAndClose()
    {
        bool autoChange = _live.AutoStart!=_draft.AutoStart;
        CommitDraft();
        _live.Save();
        if (_ui != null) AppActions.ApplyAllSettings(_live,_main,_ui,autoChange);
        Close();
    }

    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if (keyData==Keys.Escape)
        {
            if (_picking>=0) { _picking=-1; Build(); } else Close();
            return true;
        }
        if (keyData==(Keys.Control|Keys.S)) { SaveAndClose(); return true; }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button==MouseButtons.Left && e.Y<65*ScaleUi) _move=e.Location;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_move is Point pt && e.Button==MouseButtons.Left)
            Location=new Point(Left+e.X-pt.X,Top+e.Y-pt.Y);
    }
    protected override void OnMouseUp(MouseEventArgs e) { _move=null; base.OnMouseUp(e); }
}
