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
    Check(!DialStrip.Matches(cols), "Custom order keeps the standard renderer");
}
Render("taskbar",80,true,54.3f,15.6f,3.12f,.1f,18.7f/32*100,33,.26f*1024,.18f*1024);
Render("desktop",80,false,84.2f,110,95.8f,238,64,42,11.1f*1048576,88.8f*1048576);
Render("compact",40,false,99.5f,120,100,350,99.2f,40,136000000,93450000);
Render("missing",64,false,null,0,0,null,25,null,0,0);
Console.WriteLine("PASS: clean defaults, metrics, layout, scaling, missing data, power marker and custom order");
