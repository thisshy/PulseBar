using LiteMonitor;
using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices;
using System.Drawing.Imaging;

static void Check(bool pass, string info)
{
    if (!pass) throw new InvalidOperationException(info);
}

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
    Check(width == height * 8 && cols.Sum(c => c.Bounds.Width) == width, "No overlap");
    Check(cols.All(c => c.BoundsTop.Bottom == c.BoundsBottom.Top), "Row alignment");
    Check(MetricUtils.GetValueStr("GPU.Power", 11).StartsWith('≈') == estimated, "Power marker");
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
Render("missing",64,false,null,0,0,null,25,null,0,0);
Console.WriteLine("PASS: clean defaults, metrics, layout, scaling, missing data, power marker and custom order");

config.Language="zh";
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
    Click("CPU 温度");
    Snap("choices");
    Click("返回");
    Click("核显补充读取");
    Check(config.UseIntegratedGpuFallback,"Closing settings must discard edits");
    Click("核显补充读取");
    Click("刷新间隔 2 秒");
    Click("传感器"); Click("外观"); Click("显示");
    var first=ButtonNamed("CPU 温度");
    var third=ButtonNamed("GPU 使用率");
    var release=new MouseEventArgs(MouseButtons.Left,1,third.Left-first.Left+10,10,0);
    InvokeControl(first,"OnMouseUp",release);
    Check(items[0].TaskbarSortIndex<items[2].TaskbarSortIndex,"Draft must stay isolated");
    form.CommitDraft();
    Check(items[2].TaskbarSortIndex==1 && items[0].TaskbarSortIndex==3,"Card swap uses column-major order");
    Check(config.RefreshMs==2000,"Refresh interval survives tab switches");
    Click("GPU 使用率"); Click("GPU 温度");
    form.CommitDraft();
    Check(config.MonitorItems.Count(i=>i.VisibleInTaskbar)==8 && !items[2].VisibleInTaskbar,"Replacement keeps eight slots");
    Check(config.UseIntegratedGpuFallback,"Device-specific sensor preference preserved");
    form.Fit(192,new Rectangle(0,0,1280,720));
    Check(form.Width<=1280 && form.Height<=720,"Settings stay on screen");
}
float?[] hover=[9.53f,64.2f,2900f,18.1f,5.2f,19.7f/32*100,33,21.8f*1024,4.84f*1024];
Check(hover.Length==Settings.HoverKeys.Length,"Uptime and nine numeric metrics");
void Popup(string name, int scale, float?[] data)
{
    using var b=new Bitmap(228*scale,426*scale);
    using var g=Graphics.FromImage(b);
    LiteMonitor.src.UI.Helpers.LiteTooltipForm.Draw(g,b.Size,config,data,97_740_000);
    b.Save(Path.Combine(output,name+".png"),ImageFormat.Png);
}
Popup("popup",2,hover);
Popup("popup-100",1,hover);
Popup("unavailable",1,[null,float.NaN,0,108.8f,100,99.97f,56,1024*1024*200,0]);
Console.WriteLine("PASS: settings tabs, screen fit, draft, reorder, replacement, sensor preference and numeric popup");
