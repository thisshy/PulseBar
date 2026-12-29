using LiteMonitor.src.Core;
using System.Drawing.Drawing2D;
using LiteMonitor.src.Core.Actions;
using LiteMonitor.src.SystemServices;
using static System.Drawing.StringAlignment;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI;

public sealed partial class SettingsForm : Form
{
    private const int W = 664, H = 520;
    private static Color Bar => Raised;
    private readonly Settings _live, _draft;
    private readonly UIController? _ui;
    internal Func<string,float?>? ReadCached { get; init; }
    private readonly MainForm _main;
    private readonly bool _zh;
    private readonly List<Face> _cards = new();
    private readonly List<string> _slots;
    private int _tab, _hoverSlot=-1;
    private bool _orderChanged;
    private bool _edited;
    private Point? _move;
    private float ScaleUi => ClientSize.Width/(float)W;
    private string T(string zh,string en) => _zh ? zh : en;
    private string NameOf(string key) => MetricCatalog.Name(key,_zh);
    private static int Px(float n) => (int)Math.Round(n);
    private Face? _save;
    private readonly List<Face> _tabs=new();
    private readonly static int[] TabKeys=[0,3,4,1,2];
    private readonly Motion _slide;
    private float _fromTab,_toTab;
    private float TabPosition => _fromTab+(_toTab-_fromTab)*_slide.Ease;

    private sealed class Face : SurfaceButton
    {
        internal required Action<Graphics,bool> Draw { get; init; }
        internal required Size LogicalSize { get; init; }
        internal bool CheckedState { get; set; }
        private bool _vacant;
        internal void Bind(bool available)
        {
            if (_vacant==!available) return;
            _vacant=!available;
            TabStop=available;
            SetStyle(ControlStyles.Selectable,available);
            Cursor=available ? Cursors.Hand : Cursors.Default;
            _pulse?.Stop();
            Invalidate();
        }
        internal float Phase => _pulse?.Progress??1;
        private Motion? _pulse;
        internal void Pulse(int ms=220)
        {
            if (!Visible || !Motion.Allowed) return;
            (_pulse??=new Motion(Invalidate)).Start(ms);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) _pulse?.Dispose();
            base.Dispose(disposing);
        }
        protected override AccessibleObject CreateAccessibilityInstance() => new FaceAccessibility(this);
        private sealed class FaceAccessibility(Face face) : ButtonBaseAccessibleObject(face)
        {
            public override AccessibleStates State => face._vacant ? AccessibleStates.Invisible : base.State |
                (face.CheckedState ? AccessibleStates.Checked : AccessibleStates.None);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Surface);
            if (_vacant) return;
            int w=LogicalSize.Width,h=LogicalSize.Height;
            Prepare(g,Size,w,h);
            Draw(g,Hot);
            if (Heat>0) Box(g,new(1,1,w-2,h-2),7,Color.FromArgb((int)(24*Heat),Title));
            if (Focused && ShowFocusCues) Box(g,new(1,1,w-2,h-2),7,Color.Transparent,Ice);
        }
    }

    public SettingsForm(Settings cfg, UIController? ui, MainForm mainForm)
    {
        _slide=new Motion(()=>{ foreach (var t in _tabs) t.Invalidate(); });
        _live = cfg; _draft = cfg.DeepClone(); _ui = ui; _main = mainForm;
        if (ui!=null) ReadCached=ui.CachedReading;
        _zh = cfg.Language.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        var current = cfg.MonitorItems.Where(i=>i.VisibleInTaskbar).OrderBy(i=>i.TaskbarSortIndex).Select(i=>i.Key).ToArray();
        _slots = current.Where(MetricCatalog.All.Contains).Distinct().ToList();
        _hover.AddRange(MetricCatalog.NormalizeHover(cfg.HoverKeys));
        Text = T("PulseBar 设置","PulseBar settings");
        Icon = Properties.Resources.AppIcon;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Surface;
        DoubleBuffered = true;
        _savedNotice.Tick+=(_,_)=>{ _savedNotice.Stop(); _save?.Invalidate(); };
        Fit(DeviceDpi,Screen.FromPoint(Cursor.Position).WorkingArea);
        if (ui!=null) ui.ReadingsUpdated+=ReadingsUpdated;
        DpiChanged += (_,e) => Fit(e.DeviceDpiNew,Screen.FromRectangle(e.SuggestedRectangle).WorkingArea);
    }

    internal void Fit(int dpi,Rectangle area)
    {
        EndMirror();
        float scale = Math.Min(dpi/96f, Math.Min((area.Width-32f)/W,(area.Height-32f)/H));
        ClientSize = new Size(Px(W*scale),Px(H*scale));
        Corners(this,18*scale);
        Build();
    }

    public void SwitchPage(string key) => SelectTab(key switch
    {
        "Sensors"=>1, "Appearance"=>2, "Hover"=>3, "Order"=>4, _=>0
    });

    private void SelectTab(int tab)
    {
        EndMirror();
        if (_tab==tab) return;
        bool wasPicker=Picking;
        if (wasPicker) _searchState[_tab]=(_query,_filter);
        _previewAll=false;
        _tab=tab;
        _fromTab=TabPosition;
        _toTab=Array.IndexOf(TabKeys,_tab);
        if (Picking && wasPicker)
        {
            RestorePicker();
            Invalidate(HeaderBounds);
        }
        else Build(false);
        foreach (var t in _tabs) t.CheckedState=t==_tabs[(int)_toTab];
        if (Visible) _slide.Start(215);
        else { _slide.Stop(); foreach (var t in _tabs) t.Invalidate(); }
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

    private void Build(bool frame=true)
    {
        EndMirror();
        SuspendLayout();
        try
        {
            _hoverSlot=-1;
            _cards.Clear(); _filters.Clear(); _results.Clear();
            _sensorRows.Clear(); _previewRows.Clear();
            _search=null; _clear=null; _copy=null; _nothing=null;
            int keep=frame ? 0 : _tabs.Count+2;
            while (Controls.Count>keep) Controls[^1].Dispose();
            if (frame) BuildFrame();
            if (Picking) BuildPicker();
            else if (_tab==4) BuildOrder();
            else if (_tab==1) BuildSensors();
            else BuildStyle();
            ActionButton(T("取消","Cancel"),446,471,82,false,Close);
            _save=Add(T("保存","Save"),540,471,98,32,(g,over)=>{
                bool saved=_savedNotice.Enabled;
                var color=saved ? Mint : Ice;
                Box(g,new(1,1,96,30),9,over ? Mix(color,Title,.12f) : color);
                Label(g,saved ? T("已保存","Saved") : _edited ? T("保存更改","Apply") : T("保存","Save"),0,16,98,14,Surface,true,Center);
                Motion.Shine(g,new(1,1,96,30),9,_save!.Phase,Title);
            },SaveChanges);
        }
        finally { ResumeLayout(true); }
        Invalidate();
    }

    private void BuildFrame()
    {
        _tabs.Clear();
        string[] titles=[T("任务栏","Taskbar"),T("浮窗","Popup"),T("排列","Order"),T("传感器","Sensors"),T("常规","General")];
        for(int i=0;i<TabKeys.Length;i++)
        {
            int pos=i, index=TabKeys[i];
            var btn=Add(titles[i],181+74*i,17,74,34,(g,over)=>{
                Box(g,new(-5-pos*74,0,380,34),10,Sheet);
                float x=(TabPosition-pos)*74+3;
                float reach=_slide.Running ? 16*MathF.Sin(MathF.PI*_slide.Progress) : 0;
                if (x-reach<74 && x+68+reach>0) Motion.Tab(g,x,reach);
                if (over && index!=_tab) Box(g,new(3,3,68,28),8,Color.FromArgb(19,Ice));
                Label(g,titles[pos],0,17,74,13,index==_tab?Ice:Muted,index==_tab,Center);
            },()=>SelectTab(index));
            btn.CheckedState=index==_tab;
            _tabs.Add(btn);
        }
        Add(T("切换主题","Switch theme"),567,18,32,32,(g,over)=>{
            if(over) Box(g,new(1,1,30,30),8,Raised);
            Symbol(g,Light?"moon":"sun",16,16,over ? Ice : Muted);
        },SwitchTheme);
        Add(T("关闭","Close"),609,18,32,32,(g,over)=>{
            if (over) Box(g,new(1,1,30,30),8,Color.FromArgb(42,Coral));
            Symbol(g,"close",16,16,over ? Coral : Muted);
        },Close);
    }

    private static void DrawAction(Graphics g,string caption,int width,bool primary,bool over)
    {
        if (primary || over) Box(g,new(.5f,.5f,width-1,31),8,primary ? Selected : Raised);
        Label(g,caption,0,16,width,13,primary ? Ice : over ? Title : Muted,primary,Center);
    }
    private void ActionButton(string caption,int x,int y,int width,bool primary,Action click) =>
        Add(caption,x,y,width,32,(g,over)=>DrawAction(g,caption,width,primary,over),click);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        Prepare(g,ClientSize,W,H);
        Box(g,new(.5f,.5f,W-1,H-1),18,Surface,Edge);
        Brand(g,23,17,34);
        Label(g,"PulseBar",65,34,110,20,Title,true,Near,true);
        Box(g,new(176,17,380,34),10,Sheet);
        using var pen=new Pen(SoftLine);
        g.DrawLine(pen,24,66,640,66);
        g.DrawLine(pen,24,457,640,457);
        if (Picking) { DrawPicker(g); return; }
        if (_tab==1)
        {
            Label(g,T("硬件来源","Sources"),25,97,295,19,Title,true);
            Label(g,_sensorDetail ? T("0 RPM 表示已读到零转速。风扇编号对应固件通道。","0 RPM is a reported value. Numbers follow firmware channels.") :
                T("自动选择会跟随当前设备，也可手动指定","Use automatic detection or select a device"),25,487,403,12,Muted);
        }
        if (_tab==2) Label(g,T("更改保存在当前设备","Settings apply to this device"),25,487,368,12,Muted);
        if (_tab==4) DrawOrder(g);
    }

    private void BuildSensors()
    {
        ActionButton(T("主要设备","Devices"),354,81,118,!_sensorDetail,()=>{ _sensorDetail=false; Build(false); });
        ActionButton(T("风扇与温度","Fans & temps"),480,81,154,_sensorDetail,()=>{ _sensorDetail=true; Build(false); });
        if (_sensorDetail)
        {
            static IEnumerable<(string,string)> Fans()=>HardwareMonitor.ListAllFans().Select(s=>(s,s));
            Source(158,"CPU.Fan",NameOf("CPU.Fan"),()=>_draft.PreferredCpuFan,s=>_draft.PreferredCpuFan=s,Fans);
            Source(230,"CASE.Fan",NameOf("CASE.Fan"),()=>_draft.PreferredCaseFan,s=>_draft.PreferredCaseFan=s,Fans);
            Source(302,"CPU.Pump",T("CPU 水泵","CPU pump"),()=>_draft.PreferredCpuPump,s=>_draft.PreferredCpuPump=s,Fans);
            Source(374,"MOBO.Temp",T("主板温度","Board temp"),()=>_draft.PreferredMoboTemp,s=>_draft.PreferredMoboTemp=s,
                ()=>HardwareMonitor.ListAllMoboTemps().Select(s=>(s,s)));
            return;
        }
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
        Toggle(90,"dial",T("极简双行布局","Minimal taskbar"),T("相邻两项排成一列，宽度随选择变化","Two readings per column. Width follows your selection."),
            ()=>_draft.EnableDialStrip,v=>{ _draft.EnableDialStrip=v; if(v) _draft.TaskbarSingleLine=false; });
        BuildTaskbarFont(132);
        Segments(174,"MEM.Load",T("内存显示","Memory"),[T("容量","Size"),T("百分比","Percent")],
            [1,0],()=>_draft.MemoryDisplayMode,v=>_draft.MemoryDisplayMode=v);
        Toggle(216,"eye",T("悬停显示详情","Hover details"),T("鼠标移至任务栏面板时显示实时读数","Show live readings over the taskbar"),
            ()=>_draft.TaskbarHoverShowAll,v=>{ _draft.TaskbarHoverShowAll=v; if(v && _hover.Count==0) _hover.AddRange(MetricCatalog.DefaultHover); });
        Segments(258,"scale",T("浮窗大小","Popup size"),["85%","100%","115%"],
            [85,100,115],()=>_draft.HoverScalePercent,v=>_draft.HoverScalePercent=v);
        Toggle(300,"align",T("任务栏靠左","Align left"),"",()=>_draft.TaskbarAlignLeft,v=>_draft.TaskbarAlignLeft=v);
        Segments(342,"refresh",T("刷新间隔","Refresh interval"),["0.5 "+T("秒","s"),"1 "+T("秒","s"),"2 "+T("秒","s")],
            [500,1000,2000],()=>_draft.RefreshMs,v=>_draft.RefreshMs=v);
        Toggle(384,"effects",T("界面动效","Interface motion"),T("仅在操作时播放，跟随系统动画偏好","Short transitions that respect system preferences"),
            ()=>_draft.InterfaceEffects,v=>{ _draft.InterfaceEffects=v; Motion.Effects=v; });
        Toggle(426,"start",T("开机启动","Run at sign-in"),"",()=>_draft.AutoStart,v=>_draft.AutoStart=v);
    }

    private void BuildTaskbarFont(int y)
    {
        string name = T("任务栏字号", "Taskbar text size");
        var preview = Add(name, 24, y-21, 416, 42, (g,_) => {
            Box(g,new(0,1,616,40),9,Sheet);
            Label(g,"Aa",7,21,30,14,Ice,true,Center,true);
            Label(g,name,46,21,152,13.5f,Title,true);
            float size = DialStrip.TextSize / 2 * _draft.TaskbarFontScale;
            Label(g,"CPU",202,21,68,size,Ice,true,Far,true);
            Label(g,"54.3 °C",278,21,120,size,Title,true,Near,true);
        },()=>{});
        preview.TabStop = false;
        preview.Cursor = Cursors.Default;
        var value = Add(name,478,y-21,62,42,(g,_) => {
            Box(g,new(-12,1,86,40),9,Sheet);
            Label(g,$"{_draft.TaskbarFontScalePercent}%",0,21,62,14,Ice,true,Center,true);
        },()=>{});
        value.TabStop = false;
        value.Cursor = Cursors.Default;
        void UpdateValue()
        {
            value.AccessibleName = $"{name} {_draft.TaskbarFontScalePercent}%";
            value.Invalidate();
            preview.Invalidate();
        }
        void Step(string action, string caption, int x, int w, int delta)
        {
            Add(action,x,y-21,w,42,(g,over) => {
                Box(g,new(-12,1,w+(delta==0 ? 12 : 24),40),9,Sheet);
                Box(g,new(1,7,delta==0 ? w-9 : w-2,28),7,over ? Edge : Raised);
                Label(g,caption,0,21,delta==0 ? w-8 : w,delta==0 ? 12.5f : 17,over ? Ice : Title,false,Center);
            },()=>{
                int before = _draft.TaskbarFontScalePercent;
                _draft.TaskbarFontScalePercent = delta == 0 ? 100 : before + delta;
                if (before == _draft.TaskbarFontScalePercent) return;
                UpdateValue();
                MarkChanged();
            });
        }
        Step(T("减小任务栏字号","Decrease taskbar text size"),"−",440,38,-5);
        Step(T("增大任务栏字号","Increase taskbar text size"),"+",540,38,5);
        Step(T("还原任务栏字号","Reset taskbar text size"),T("还原","Reset"),578,62,0);
        UpdateValue();
    }

    private void Fallback(int y) => Toggle(y,"gpu",T("核显补充读取","Integrated GPU fallback"),
        T("仅此设备 · 标准传感器缺少读数时启用，≈ 表示估算","This device only · ≈ marks estimated power"),
        ()=>_draft.UseIntegratedGpuFallback,v=>_draft.UseIntegratedGpuFallback=v);

    private static void Row(Graphics g,string icon,string name,string hint,bool over)
    {
        Box(g,new(0,1,616,53),10,over ? Raised : Sheet);
        Symbol(g,icon,21,27,icon=="gpu" ? Lilac : Ice);
        Label(g,name,45,hint.Length==0?27:17,350,14,Title,true);
        if (hint.Length>0) Label(g,hint,45,38,485,12,Muted);

    }

    private void Toggle(int y,string icon,string name,string hint,Func<bool> get,Action<bool> set)
    {
        Face face=null!;
        int h=_tab==2 ? 42 : 55;
        face=Add(name,24,y-h/2,616,h,(g,over)=>{
            if (h==42)
            {
                Box(g,new(0,1,616,40),9,over ? Raised : Sheet);
                Symbol(g,icon,22,21,Ice);
                Label(g,name,46,hint.Length==0 ? 21 : 12.5f,420,13.5f,Title,true);
                if (hint.Length>0) Label(g,hint,46,30,506,11.5f,Muted);
            }
            else Row(g,icon,name,hint,over);
            bool on=get();
            float t=face.Phase;
            float t2=1-t;
            float f=1- t2*t2*(2.65f*t2-1.65f);
            float amount=on ? f : 1-f;
            Color tint=icon=="gpu" ? Lilac : Ice;
            float cy=h*.5f;
            Box(g,new(561,cy-10,40,20),10,Mix(Edge,tint,Math.Clamp(amount,0,1)));
            using var knob=new SolidBrush(on ? Surface : Light ? Sheet : Muted);
            g.FillEllipse(knob,564+20*amount,cy-7,14,14);
        },()=>{ set(!get()); face.CheckedState=get(); face.Pulse(); face.Invalidate();MarkChanged(); });
        face.AccessibleRole=AccessibleRole.CheckButton;
        face.CheckedState=get();
        face.AccessibleDescription=hint;
    }

    private void Segments(int y,string icon,string name,string[] names,int[] values,Func<int> get,Action<int> set)
    {
        var label=Add(name,24,y-21,416,42,(g,_)=>{
            Box(g,new(0,1,616,40),9,Sheet);
            Symbol(g,icon,22,21,Ice);Label(g,name,46,21,350,13.5f,Title,true);
        },()=>{});
        label.TabStop=false;
        label.Cursor=Cursors.Default;
        var buttons=new List<Face>();
        int width=192/names.Length;
        for (int i=0;i<names.Length;i++)
        {
            int index=i;
            var choice=Add(name+" "+names[index],440+i*width,y-21,width,42,(g,over)=>{
                Box(g,new(-10,1,220,40),9,Sheet);
                bool active=get()==values[index];
                Box(g,new(1,7,width-2,28),7,active ? Selected : over ? Edge : Raised);
                Label(g,names[index],0,21,width,12.5f,active ? Ice : Muted,active,Center);
            },()=>{
                if (get()==values[index]) return;
                set(values[index]); MarkChanged();
                for(int j=0;j<buttons.Count;j++) {buttons[j].CheckedState=j==index;buttons[j].Invalidate();}
            });
            choice.CheckedState=get()==values[i];
            buttons.Add(choice);
        }
        var cap=Add("",632,y-21,8,42,(g,_)=>Box(g,new(-14,1,22,40),9,Sheet),()=>{});
        cap.Cursor=Cursors.Default;
        cap.TabStop=false;
    }

    private bool SourceChanged(string key) => key switch
    {
        "CPU.Fan" => _draft.PreferredCpuFan!=_live.PreferredCpuFan,
        "CASE.Fan" => _draft.PreferredCaseFan!=_live.PreferredCaseFan,
        "CPU.Pump" => _draft.PreferredCpuPump!=_live.PreferredCpuPump,
        "MOBO.Temp" => _draft.PreferredMoboTemp!=_live.PreferredMoboTemp,
        _ => false
    };

    private void Source(int y,string icon,string name,Func<string> get,Action<string> set,
        Func<IEnumerable<(string label,string value)>> list)
    {
        Face face=null!;
        string automatic=T("自动选择","Automatic");
        string selected=string.IsNullOrEmpty(get()) ? automatic : get();
        face=Add(name,24,y-27,616,55,(g,over)=>{
            bool firmware=icon switch { "CPU.Fan"=>FirmwareFans.ChannelOne, "CASE.Fan"=>FirmwareFans.ChannelTwo, _=>false };
            float? value=_sensorDetail ? ReadCached?.Invoke(icon) : null;
            bool hasData=value.HasValue && float.IsFinite(value.Value);
            string source=firmware ? T("固件通道","Firmware") : "";
            string info=hasData ? (icon=="MOBO.Temp" ? $"{value:0.#} °C" : $"{value:0} RPM") :
                !_live.IsAnyEnabled(icon) ? T("未启用","Off") : T("暂无读数","No reading");
            if(firmware && value==0) source=T("固件已返回零转速","Zero reported");
            if(_sensorDetail && SourceChanged(icon))
            {
                source="";
                info=T("保存后读取","After saving");
                hasData=false;
            }
            string caption=_sensorDetail ? NameOf(icon) : name;
            Row(g,icon,caption,source,over);
            if(_sensorDetail)
            {
                var color=hasData ? value==0?Ice:Mint : Muted;
                Box(g,new(183,12,128,30),8,Mix(Sheet,color,.08f));
                Label(g,info,184,27,126,14,color,hasData,Center,hasData);
            }
            int left=_sensorDetail?334:190;
            Box(g,new(left,8,603-left,38),8,over ? Surface : Raised,over ? Ice : Edge);
            Label(g,face.Enabled ? selected : T("正在读取…","Reading…"),left+14,27,545-left,13,Title);
            using var p=new Pen(Muted,1.5f);
            g.DrawLines(p,new Point[]{new(576,25),new(581,30),new(586,25)});
        },async ()=>{
            face.Enabled=false;
            int request=++_sourceRequest;
            (string label,string value)[] choices;
            try { choices=await Task.Run(()=>list().ToArray()); }
            catch (Exception ex)
            {
                if (!face.IsDisposed && request==_sourceRequest) MessageBox.Show(this,ex.Message,Text);
                return;
            }
            finally { if (!face.IsDisposed) face.Enabled=true; }
            if (face.IsDisposed || !Visible || request!=_sourceRequest) return;
            var menu=MenuManager.CreateMenu(true);
            menu.Closed+=(_,_)=>{ if (!IsDisposed && IsHandleCreated) BeginInvoke(menu.Dispose); else menu.Dispose(); };
            foreach (var item in choices.Prepend((label:automatic,value:"")))
            {
                var option=new ToolStripMenuItem(item.label){ Checked=item.value==get(), ForeColor=Title, BackColor=Bar };
                option.Click+=(_,_)=>{ selected=item.label; set(item.value); MarkChanged(); face.Invalidate(); };
                menu.Items.Add(option);
            }
            menu.Show(face,new Point(face.Width,face.Height),ToolStripDropDownDirection.BelowLeft);
        });
        if (_sensorDetail) _sensorRows.Add(face);
    }

    internal void CommitDraft() => ApplyDraft(_live);

    private void ApplyDraft(Settings target)
    {
        if (_orderChanged)
        {
            foreach (var item in target.MonitorItems)
            {
                int i=_slots.IndexOf(item.Key);
                item.VisibleInTaskbar=i>=0;
                if (i>=0) item.TaskbarSortIndex=i+1;
            }
            _draft.TaskbarSingleLine=false;
            target.ShowTaskbar=_slots.Count>0;
            if (!target.ShowTaskbar) target.HideTrayIcon=false;
        }
        target.HoverKeys=_hover.ToArray();
        if (_hover.Count==0) _draft.TaskbarHoverShowAll=false;
        target.PreferredCpuFan=_draft.PreferredCpuFan;
        target.PreferredCpuPump=_draft.PreferredCpuPump;
        target.PreferredCaseFan=_draft.PreferredCaseFan;
        target.PreferredMoboTemp=_draft.PreferredMoboTemp;
        target.LightAppearance=_draft.LightAppearance;
        target.InterfaceEffects=_draft.InterfaceEffects;
        target.AutoStart=_draft.AutoStart;
        target.RefreshMs=_draft.RefreshMs;
        target.UseIntegratedGpuFallback=_draft.UseIntegratedGpuFallback;
        target.EnableDialStrip=_draft.EnableDialStrip;
        target.TaskbarSingleLine=_draft.TaskbarSingleLine;
        target.MemoryDisplayMode=_draft.MemoryDisplayMode;
        target.TaskbarHoverShowAll=_draft.TaskbarHoverShowAll;
        target.TaskbarFontScalePercent=_draft.TaskbarFontScalePercent;
        target.HoverScalePercent=_draft.HoverScalePercent;
        target.TaskbarAlignLeft=_draft.TaskbarAlignLeft;
        target.PreferredGpu=_draft.PreferredGpu;
        target.PreferredDisk=_draft.PreferredDisk;
        target.PreferredNetwork=_draft.PreferredNetwork;
    }

    private readonly System.Windows.Forms.Timer _savedNotice=new() { Interval=1400 };

    private void SaveChanges()
    {
        bool autoChange=_live.AutoStart!=_draft.AutoStart;
        bool fontChanged = _live.TaskbarFontScalePercent != _draft.TaskbarFontScalePercent;
        bool layoutChanged=_orderChanged || !_live.HoverKeys.SequenceEqual(_hover) ||
            _live.PreferredCpuFan!=_draft.PreferredCpuFan || _live.PreferredCpuPump!=_draft.PreferredCpuPump ||
            _live.PreferredCaseFan!=_draft.PreferredCaseFan || _live.PreferredMoboTemp!=_draft.PreferredMoboTemp ||
            _live.PreferredGpu!=_draft.PreferredGpu || _live.PreferredDisk!=_draft.PreferredDisk ||
            _live.PreferredNetwork!=_draft.PreferredNetwork || _live.RefreshMs!=_draft.RefreshMs ||
            _live.EnableDialStrip!=_draft.EnableDialStrip || _live.MemoryDisplayMode!=_draft.MemoryDisplayMode ||
            _live.UseIntegratedGpuFallback!=_draft.UseIntegratedGpuFallback ||
            _live.TaskbarHoverShowAll!=_draft.TaskbarHoverShowAll || _live.TaskbarAlignLeft!=_draft.TaskbarAlignLeft ||
            _live.HoverScalePercent!=_draft.HoverScalePercent || _live.TaskbarSingleLine!=_draft.TaskbarSingleLine;
        bool visibilityChange=_orderChanged && _live.ShowTaskbar!=(_slots.Count>0);
        // Stage from the current live settings so sensor records updated since opening are kept.
        var candidate=_live.DeepClone();
        ApplyDraft(candidate);
        if (!candidate.TrySave(out var error))
        {
            MessageBox.Show(this,T("保存失败，请检查配置文件。","Unable to save the settings.")+
                Environment.NewLine+error,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return;
        }
        CommitDraft();
        _orderChanged=false;
        _edited=false;
        if (_ui!=null)
        {
            if (autoChange) AppActions.ApplyAutoStart(_live);
            if (fontChanged) TaskbarRenderer.ReloadStyle(_live);
            if (layoutChanged) AppActions.ApplyMonitorLayout(_ui,_main,false);
            else if (fontChanged) AppActions.ReloadTaskbarWindows();
            if (visibilityChange) AppActions.ApplyVisibility(_live,_main);
        }

        // Keep focus, the search box, filters and the current page intact.
        _savedNotice.Stop();
        _savedNotice.Start();
        _save?.Pulse(460);
        _save?.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            EndMirror();
            _slide.Dispose();
            _savedNotice.Dispose();
            if (_ui!=null) _ui.ReadingsUpdated-=ReadingsUpdated;
            Motion.Effects=_live.InterfaceEffects;
            ApplyTheme(_live.LightAppearance);
        }
        base.Dispose(disposing);
    }

    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if (keyData is (Keys.Control|Keys.Tab) or (Keys.Control|Keys.Shift|Keys.Tab))
        {
            int step=(keyData&Keys.Shift)==0 ? 1 : -1;
            SelectTab(TabKeys[(Array.IndexOf(TabKeys,_tab)+step+TabKeys.Length)%TabKeys.Length]);
            _tabs[Array.IndexOf(TabKeys,_tab)].Focus();
            return true;
        }
        if (ActiveControl is Face focused && MoveFocus(focused,keyData)) return true;
        if (Picking && keyData==(Keys.Control|Keys.F)) { _search?.Focus(); _search?.SelectAll(); return true; }
        if (keyData==Keys.Escape && _previewAll) { _previewAll=false; Build(false); return true; }
        if (keyData==Keys.Escape && Picking && _query.Length>0) { _search?.Clear(); return true; }
        if (keyData==Keys.Escape && Picking && _filter!=0) { _filter=0; RefreshResults(); return true; }
        if (keyData==Keys.Escape)
        {
            Close();
            return true;
        }
        if (keyData==(Keys.Control|Keys.S)) { SaveChanges(); return true; }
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
