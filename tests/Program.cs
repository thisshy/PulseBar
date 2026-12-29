using LiteMonitor;
using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices;
using System.Drawing.Imaging;

static void Check(bool pass, string info)
{
    if (!pass) throw new InvalidOperationException(info);
}

if (args is ["--interface",var dest]) { Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException); InterfaceCheck.Run(dest); return; }
if (args is ["--benchmark"]) { InteractionCheck.Run(); return; }
if (args is ["--storage"]) { PersistenceCheck.Run(); return; }
if (args is ["--hardware"]) { HardwareCheck.Run(); return; }
if (args is ["--firmware-fans"])
{
    using var fans = new FirmwareFans();
    fans.Update(true, true);
    string Reading(string key) => fans.Get(key)?.ToString("0") ?? "unavailable";
    Console.WriteLine($"Firmware channel 1: {Reading("CPU.Fan")}, channel 2: {Reading("CASE.Fan")}");
    return;
}

Check(Radeon780M.ClockMHz(800_000_000)==800 && Radeon780M.ClockMHz(800)==800 && Radeon780M.ClockMHz(0)==null, "GPU clock units");
var config = Settings.Load();
Check(!config.UseIntegratedGpuFallback, "A clean install must use native sensors");
Check(config.EnableDialStrip && !config.TaskbarSingleLine, "Default dial layout");
var items = config.MonitorItems.Where(i => i.VisibleInTaskbar).OrderBy(i => i.TaskbarSortIndex).ToList();
Check(items.Select(i => i.Key).SequenceEqual(DialStrip.Keys), "Default taskbar order");
Settings.DetectedRamTotalGB = 32;
using (var menu = MenuManager.Build(null!, config, null))
{
    var commands = menu.Items.OfType<ToolStripMenuItem>().ToArray();
    Check(commands.Length == 4 && commands.All(i => !i.HasDropDownItems), "Four monitoring commands, no utility submenus");
}
foreach (int dpi in new[] { 96, 120, 144, 168, 192, 240 })
{
    var layout = new MenuManager.CommandLayout(dpi);
    int rowHeight = (int)MathF.Round(30 * layout.Scale);
    foreach (int labelWidth in new[] { 26, 72, 181 })
    {
        var text = layout.TextBounds(layout.WidthFor(labelWidth), rowHeight);
        Check(text.Left - layout.IconCenter >= 15 * layout.Scale, "Menu icon and text must not overlap");
        Check(text.Width >= labelWidth && text.Top + text.Bottom == rowHeight, "Menu text fits and shares icon center");
    }
}
var output = Directory.CreateDirectory(args[0]).FullName;
void Render(string name, int height, bool estimated, params float?[] values)
{
    Radeon780M.PowerEstimated = estimated;
    var data = items.Select((item,i) => new MetricItem {
        Key = item.Key, BoundConfig = item, Value = values[i], DisplayValue = values[i] ?? 0
    }).ToArray();
    var cols = data.Chunk(2).Select(pair => new Column {Top=pair[0], Bottom=pair[1]}).ToList();
    Check(DialStrip.Matches(cols), "Expected dial strip");
    int width = DialStrip.Layout(cols, height);
    Check(width == (height * 576 + 40) / 80, "Compact four-column width");
    Check(cols.Sum(c => c.Bounds.Width) == width && cols.All(c => c.Bounds.Height == height), "Full-height columns");
    Check(cols.All(c => c.BoundsTop.Bottom == c.BoundsBottom.Top), "Row alignment");
    Check(MetricUtils.GetValueStr("GPU.Power", 11).StartsWith('≈') == estimated, "Power marker");
    Check(!MetricUtils.GetValueStr("GPU.Power", 11, showEstimate:false).Contains('≈'), "Plain dial wattage");
    Check(!data[3].GetTaskbarText().Contains('≈'), "Plain compact taskbar wattage");
    Check(data[3].GetFormattedText(false).StartsWith('≈') == estimated, "Detail estimate marker");
    using var image = new Bitmap(width, height);
    using (var g = Graphics.FromImage(image)) DialStrip.Paint(g, cols, image.Size);
    image.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
    cols.Reverse();
    Check(DialStrip.Matches(cols), "Reordered cards keep the dial strip");
    (cols[0].Top,cols[2].Top)=(cols[2].Top,cols[0].Top);
    using (var g=Graphics.FromImage(image)) DialStrip.Paint(g,cols,image.Size);
    if (name=="taskbar") image.Save(Path.Combine(output,"mixed.png"),ImageFormat.Png);
    cols[0].Bottom=null;
    Check(!DialStrip.Matches(cols),"Single rows use the flexible renderer");
}
Render("taskbar",80,true,54.3f,15.6f,3.12f,.1f,18.7f/32*100,33,.26f*1024,.18f*1024);
Render("desktop",80,false,84.2f,110,95.8f,238,64,42,11.1f*1048576,88.8f*1048576);
Render("compact",40,false,99.5f,120,100,350,99.2f,40,136000000,93450000);
Render("wide",80,false,100,1000,100,999,99.9f,99.9f,1023*1048576f,1023*1024f);
Render("missing",64,false,null,0,0,null,25,null,0,0);
Console.WriteLine("PASS: clean defaults, metrics, layout, scaling, missing data, power marker and custom order");

config.Language="zh";
LanguageManager.Load("zh");
config.AutoStart=true;
config.UseIntegratedGpuFallback=true;
var workingArea=new Rectangle(0,0,2560,1440);
using (var form=new LiteMonitor.src.UI.SettingsForm(config,null,null!))
{
    void Snap(string file)
    {
        using var b=new Bitmap(form.Width,form.Height);
        foreach(Control control in form.Controls) _=control.Handle;
        form.DrawToBitmap(b,form.ClientRectangle);
        foreach(Control control in form.Controls)
            if (control.AccessibleName=="保存") Check(b.GetPixel(control.Left+control.Width/4,control.Top+control.Height/2).G>140,"Child controls painted");
        b.Save(Path.Combine(output,file+".png"),ImageFormat.Png);
    }
    _=form.Handle;
    form.Fit(144,workingArea);
    Snap("settings");
    form.Fit(96,workingArea);
    form.SwitchPage("Sensors");
    Snap("sensors");
    form.SwitchPage("Appearance");
    Snap("appearance");
    form.SwitchPage("Taskbar");
    Snap("display");
    Control ButtonNamed(string name) => form.Controls.Cast<Control>().Single(b=>b.AccessibleName==name);
    void InvokeControl(Control button, string method, EventArgs e)
    {
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        button.GetType().GetMethod(method,flags)!.Invoke(button,[e]);
    }
    void Click(string name) => InvokeControl(ButtonNamed(name),"OnClick",EventArgs.Empty);
    Snap("choices");
    int OptionsCount() => form.Controls.Cast<Control>().Count(c=>MetricCatalog.All.Contains(c.AccessibleDescription));
    Check(OptionsCount()==32,"All 32 options available at once");
    Click("电池");
    Check(OptionsCount()==4,"Battery category");
    Click("全部");
    var search=form.Controls.OfType<TextBox>().Single();
    search.Text="风扇";
    Check(OptionsCount()==3,"Fan search");
    Snap("filter");
    search.Text="gpu.";
    Check(OptionsCount()==6,"Key search");
    search.Text="流量";
    Check(OptionsCount()==2,"Data synonym");
    search.Clear();
    Click("内网 IP");
    form.CommitDraft();
    var restored=config.DeepClone();
    Check(restored.MonitorItems.Single(m=>m.Key=="DASH.IP").VisibleInTaskbar &&
        restored.MonitorItems.Count(m=>m.VisibleInTaskbar)==9,"Ninth metric does not replace an existing item");
    Click("内网 IP"); Click("CPU 温度"); form.CommitDraft();
    Check(config.MonitorItems.Count(m=>m.VisibleInTaskbar)==7,"Independent deselection");
    Click("清空"); form.CommitDraft();
    Check(!config.ShowTaskbar && !config.HideTrayIcon,"Empty taskbar leaves tray accessible");
    Click("实时帧率"); form.CommitDraft();
    Check(config.ShowTaskbar && config.MonitorItems.Count(m=>m.VisibleInTaskbar)==1,"One metric");
    Click("全选"); form.CommitDraft();
    Check(config.MonitorItems.Count(m=>m.VisibleInTaskbar)==32,"No eight-slot limit");
    Click("调整排列"); Snap("order-all");
    Click("任务栏"); Click("恢复默认"); form.CommitDraft();
    Click("浮窗"); Snap("hover-settings");
    Click("显存占用"); Click("CPU 电压"); form.CommitDraft();
    Check(config.HoverKeys.SequenceEqual(["DASH.Uptime","CPU.Load","CPU.Temp","CPU.Clock","CPU.Power","CPU.Voltage",
        "GPU.Load","GPU.VRAM","MEM.Load","DISK.Temp","NET.Up","NET.Down"]),"Picker inserts new CPU and GPU readings next to their peers");
    Click("恢复默认");
    Click("全选"); form.CommitDraft();
    Check(config.DeepClone().HoverKeys.SequenceEqual(MetricCatalog.All),"All selections survive serialization");
    Check(config.HoverKeys.Length==32 && config.MonitorItems.Count(m=>m.VisibleInTaskbar)==8,"Independent lists");
    Click("清空"); form.CommitDraft();
    Check(!config.TaskbarHoverShowAll && config.HoverKeys.Length==0,"Empty hover hides popup");
    Click("电池功耗"); Click("实时帧率"); form.CommitDraft();
    Check(config.HoverKeys.SequenceEqual(["BAT.Power","FPS"]) && config.IsAnyEnabled("BAT"),"Hover-only sensors requested");
    Click("同任务栏"); form.CommitDraft();
    Check(config.HoverKeys.SequenceEqual(DialStrip.Keys),"Copy taskbar");
    Click("恢复默认"); form.CommitDraft();
    Check(config.HoverKeys.SequenceEqual(MetricCatalog.DefaultHover),"Restore ten metrics");
    Click("传感器"); Click("风扇与温度"); Snap("fans"); Click("主要设备");
    Click("核显补充读取");
    Check(config.UseIntegratedGpuFallback,"Draft ignores unsaved edits");
    Click("核显补充读取");
    Click("常规"); Click("刷新间隔 2 秒");
    Click("任务栏"); Click("调整排列"); Snap("order");
    var first=ButtonNamed("CPU 温度");
    var third=ButtonNamed("GPU 使用率");
    var release=new MouseEventArgs(MouseButtons.Left,1,third.Left-first.Left+10,10,0);
    InvokeControl(first,"OnMouseUp",release);
    Check(items[0].TaskbarSortIndex<items[2].TaskbarSortIndex,"Draft must stay isolated");
    form.CommitDraft();
    Check(items[2].TaskbarSortIndex==1 && items[0].TaskbarSortIndex==3,"Card swap uses column-major order");
    Check(config.RefreshMs==2000,"Refresh interval survives tab switches");
    Check(config.UseIntegratedGpuFallback,"Device-specific sensor preference preserved");
    form.Fit(192,new Rectangle(0,0,1280,720));
    Check(form.Width<=1280 && form.Height<=720,"Settings stay on screen");
}
Check(MetricCatalog.All.Length==32 && MetricCatalog.All.ToHashSet().SetEquals(config.MonitorItems.Select(m=>m.Key)),"Built-in parity");
Check(MetricCatalog.NormalizeHover(["unknown", "CPU.Fan","CPU.Fan"]).SequenceEqual(["CPU.Fan"]),"Remove duplicate and invalid keys");
Check(MetricCatalog.NormalizeHover(null).SequenceEqual(MetricCatalog.DefaultHover),"Old settings upgrade");
MetricItem Sample(string key,float? value)
{
    var item=new MetricItem{Key=key,BoundConfig=config.MonitorItems.Single(m=>m.Key==key),Value=value,DisplayValue=value??0};
    item.TextValue=key switch {
        "DASH.HOST"=>"DESKTOP-EXAMPLE","DASH.Time"=>"周五 14:27:20","DASH.IP"=>"192.168.130.125",
        "DASH.Uptime"=>"1 天 3 时 9 分",_=>""};
    return item;
}
// Use both special pairs and individually labelled rows at the two common taskbar heights.
var scaleConfig = config.DeepClone();
Check(scaleConfig.TaskbarFontScalePercent == 100, "Legacy settings retain the original font");
var baseline = scaleConfig.GetStyle().Size;
foreach (int height in new[] { 40, 80 })
{
    MetricItem[] readings = height == 40
        ? [Sample("NET.Up",10.5f*1024),Sample("NET.Down",21.5f*1024),Sample("DISK.Temp",40),
           Sample("MEM.Load",45.6f),Sample("CPU.Temp",49),Sample("CPU.Power",49.8f),Sample("GPU.Temp",45),Sample("GPU.Power",22.2f)]
        : [Sample("CPU.Temp",54.1f),Sample("CPU.Power",22.9f),Sample("MEM.Load",60.3f),Sample("DISK.Temp",33),
           Sample("NET.Up",144*1024),Sample("NET.Down",12.7f*1024),Sample("CASE.Fan",2800),Sample("CPU.Fan",2500)];
    var cols = readings.Chunk(2).Select(pair=>new Column{Top=pair[0],Bottom=pair[1]}).ToList();
    var layout = new HorizontalLayout(ThemeManager.Current, 300, LayoutMode.Taskbar, scaleConfig);
    for (int percent = 80; percent <= 150; percent += 5)
    {
        scaleConfig.TaskbarFontScalePercent = percent;
        Check(layout.Build(cols,height) == height, "Fixed taskbar height");
        int width = layout.PanelWidth;
        Check(width == (height * 72 * percent + 500) / 1000 && cols[^1].Bounds.Right == width, "Taskbar text width");
        Check(Math.Abs(scaleConfig.GetStyle().Size - baseline * percent / 100f) < .001f, "Standard taskbar font");
        using var image = new Bitmap(width,height);
        using (var g=Graphics.FromImage(image)) DialStrip.Paint(g,cols,image.Size,scaleConfig.TaskbarFontScale);
        if (height == 40 && percent == 130)
        {
            // Reversed disk/RAM and GPU temperature/power used to fall back to tiny labels.
            int LabelRows(int column, int top, int bottom)
            {
                var bounds = cols[column].Bounds;
                int rows = 0;
                for (int y = top; y < bottom; y++)
                    for (int x = bounds.Left + 2; x < bounds.Left + bounds.Width * 3 / 8; x++)
                    {
                        var pixel = image.GetPixel(x, y);
                        if (Math.Max(pixel.R, pixel.G) < 100) continue;
                        rows++;
                        break;
                    }
                return rows;
            }
            int cpu = LabelRows(2, 0, height);
            Check(cpu >= 10 && Math.Abs(cpu - LabelRows(3, 0, height)) <= 1, "One matching CPU and GPU label per pair");
            Check(LabelRows(1, 0, height/2) >= cpu && LabelRows(1, height/2, height) >= cpu, "Full-size disk and memory labels");
        }
        if (percent is 80 or 100 or 125 or 130 or 150)
            image.Save(Path.Combine(output,$"font-{height}-{percent}.png"),ImageFormat.Png);
        layout.Build(cols,height,200);
        Check(layout.PanelWidth == 200 && cols[^1].Bounds.Right == 200, "Respect tray boundary after zoom");
    }
}
scaleConfig.EnableDialStrip = false;
var standardPair = new List<Column> { new() {
    Top = new MetricItem { Key="CPU.Temp", ShortLabel="CPU", Value=52.6f, DisplayValue=52.6f },
    Bottom = new MetricItem { Key="GPU.Power", ShortLabel="GPU", Value=39.4f, DisplayValue=39.4f }
} };
int originalWidth = 0;
foreach (int percent in new[] { 100, 150, 100 })
{
    scaleConfig.TaskbarFontScalePercent = percent;
    var layout = new HorizontalLayout(ThemeManager.Current, 300, LayoutMode.Taskbar, scaleConfig);
    layout.Build(standardPair,40);
    if (originalWidth == 0) originalWidth = layout.PanelWidth;
    Check(percent == 100 ? layout.PanelWidth == originalWidth : layout.PanelWidth > originalWidth, "Standard font resize and reset");
    TaskbarRenderer.ReloadStyle(scaleConfig);
    using var bitmap = new Bitmap(layout.PanelWidth,40);
    using (var g=Graphics.FromImage(bitmap))
    {
        g.Clear(Color.Black);
        TaskbarRenderer.Render(g,standardPair,false);
    }
    bitmap.Save(Path.Combine(output,$"standard-{percent}.png"),ImageFormat.Png);
}
scaleConfig.TaskbarFontScalePercent = 999;
Check(scaleConfig.TaskbarFontScalePercent == 150, "Maximum taskbar font");
scaleConfig.TaskbarFontScalePercent = -5;
Check(scaleConfig.TaskbarFontScalePercent == 80 && scaleConfig.HoverScalePercent == config.HoverScalePercent, "Independent popup scale");
Console.WriteLine("PASS: taskbar text 80–150%, fixed height, width limits and independent popup");

var all=MetricCatalog.All.Select(k=>Sample(k,MetricUtils.GetType(k) switch {
    MetricType.RPM=>1520,MetricType.FPS=>144,MetricType.Frequency=>3200,
    MetricType.DataSpeed=>128*1048576, MetricType.DataSize=>3.25f*1073741824,
    MetricType.Voltage=>1.2f,MetricType.Current=>1.65f,_=>45.9f})).ToArray();
Check(MetricUtils.GetUnitStr("GPU.VRAM",50,MetricUtils.UnitContext.Panel)=="%","Unknown VRAM capacity stays a percentage");
for (int n=1;n<=all.Length;n++)
{
    var cols=all.Take(n).Chunk(2).Select(x=>new Column {Top=x[0],Bottom=x.ElementAtOrDefault(1)}).ToList();
    Check(DialStrip.Matches(cols),"All counts have a renderer");
    int height=80;
    int w=DialStrip.Layout(cols,height,1800);
    Check(w==Math.Min(1800,144*((n+1)/2)) && cols[^1].Bounds.Right==w,"Variable width");
    Check(cols.All(c=>c.Bounds.Width>0 && (c.Bottom!=null || c.BoundsTop==c.Bounds)),"Odd tail hit target");
    using var bitmap=new Bitmap(w,height);
    using(var g=Graphics.FromImage(bitmap)) DialStrip.Paint(g,cols,bitmap.Size);
    if(n is 1 or 7 or 11 or 32) bitmap.Save(Path.Combine(output,$"items-{n}.png"),ImageFormat.Png);
}
Console.WriteLine("PASS: 1–32 taskbar counts, odd tails, overflow, clear, reorder and independent hover");
int page=0;
foreach(var eight in all.Chunk(8))
{
    var cols=eight.Chunk(2).Select(pair=>new Column{Top=pair[0],Bottom=pair[1]}).ToList();
    Check(DialStrip.Matches(cols),"All metrics supported by the dial strip");
    using var image=new Bitmap(DialStrip.Layout(cols,80),80);
    using(var g=Graphics.FromImage(image)) DialStrip.Paint(g,cols,image.Size);
    image.Save(Path.Combine(output,$"strip-{++page}.png"),ImageFormat.Png);
}
// Entries added late must move into the first block, without sorting unrelated keys.
var mixed=MetricCatalog.NormalizeHover(["DASH.Uptime","GPU.Load","MEM.Load","CPU.Clock","GPU.VRAM","NET.Up","CPU.Fan","CPU.Pump","GPU.Fan"]);
Check(mixed.SequenceEqual(["DASH.Uptime","GPU.Load","GPU.VRAM","GPU.Fan","MEM.Load","CPU.Clock","CPU.Fan","CPU.Pump","NET.Up"]),"Stable groups from older preferences");
Check(MetricCatalog.NormalizeHover(mixed).SequenceEqual(mixed),"Grouping is idempotent");
var moving=mixed.ToList();
MetricCatalog.SwapHover(moving,1,2);
Check(moving[1]=="GPU.VRAM" && moving[2]=="GPU.Load","Manual order within a block");
MetricCatalog.SwapHover(moving,2,7);
Check(moving.SequenceEqual(["DASH.Uptime","CPU.Clock","CPU.Fan","CPU.Pump","MEM.Load","GPU.VRAM","GPU.Load","GPU.Fan","NET.Up"]),"Moving a whole group");
foreach (string chip in new[]{"CPU","GPU"})
{
    var block=all.Where(x=>MetricCatalog.HoverBlock(x.Key)==chip).ToArray();
    var rest=all.Where(x=>MetricCatalog.HoverBlock(x.Key)!=chip && x.Key!="DASH.Uptime").ToArray();
    for(int n=13;n<=31;n++)
    for(int at=0;at<=n-block.Length;at++)
    {
        MetricItem[] sample=[Sample("DASH.Uptime",null),..rest.Take(at),..block,..rest.Skip(at).Take(n-block.Length-at)];
        var (size,left)=LiteMonitor.src.UI.Helpers.LiteTooltipForm.Measure(sample);
        Check(left<=at || left>=at+block.Length,"A processor group must not span columns");
        Check(size.Height==75+34*Math.Max(left,n-left),"Both columns fit the popup");
    }
}
Console.WriteLine("PASS: grouped CPU/GPU, cross-group swap, column boundaries");
void Popup(string name, int scale, MetricItem[] data)
{
    var size=LiteMonitor.src.UI.Helpers.LiteTooltipForm.DesignSize(data);
    using var b=new Bitmap(size.Width*scale,size.Height*scale);
    using var g=Graphics.FromImage(b);
    LiteMonitor.src.UI.Helpers.LiteTooltipForm.Draw(g,b.Size,config,data);
    b.Save(Path.Combine(output,name+".png"),ImageFormat.Png);
}
float?[] hover=[null,9.53f,64.2f,2900f,18.1f,5.2f,19.7f/32*100,33,21.8f*1024,4.84f*1024];
var standard=config.HoverKeys.Select((key,i)=>Sample(key,hover[i])).ToArray();
Popup("popup",2,standard);
Popup("popup-100",1,standard);
Popup("popup-all",1,all);
Popup("unavailable",1,[Sample("CPU.Pump",null),Sample("BAT.Power",float.NaN),Sample("GPU.Temp",0)]);
Console.WriteLine("PASS: 32 choices, category & text filters, hover customization, legacy config, sensor sources, hardware and text rendering");
