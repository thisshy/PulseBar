namespace LiteMonitor.src.Core;

/// <summary>The same built-in definitions drive installation, both pickers and the taskbar.</summary>
internal static class MetricCatalog
{
    internal static readonly string[] DefaultHover = ["DASH.Uptime","CPU.Load","CPU.Temp","CPU.Clock",
        "CPU.Power","GPU.Load","MEM.Load","DISK.Temp","NET.Up","NET.Down"];

    internal static readonly string[] All = SettingsHelper.BuiltIns().Select(m=>m.Key).OrderBy(Group).ToArray();

    internal static int Group(string key) => key.Split('.')[0] switch
    {
        "CPU" => 1, "GPU" => 2, "DISK" or "NET" or "DATA" => 4,
        "BAT" => 5, "DASH" => 6, _ => 3
    };

    internal static string[] NormalizeHover(IEnumerable<string>? keys)
    {
        var chosen = keys?.Where(k=>All.Contains(k)).Distinct().ToArray();
        if (chosen==null || (chosen.Length==0 && keys!.Any())) return DefaultHover.ToArray();
        // Keep each group at its first selected position and preserve the order inside it.
        return chosen.GroupBy(HoverBlock).SelectMany(block=>block).ToArray();
    }

    internal static string HoverBlock(string key) =>
        key.StartsWith("CPU.",StringComparison.Ordinal) ? "CPU" :
        key.StartsWith("GPU.",StringComparison.Ordinal) ? "GPU" : key;

    internal static void SwapHover(List<string> keys,int a,int b)
    {
        string left=HoverBlock(keys[a]), right=HoverBlock(keys[b]);
        if (left==right)
        {
            (keys[a],keys[b])=(keys[b],keys[a]);
            return;
        }
        var blocks=keys.GroupBy(HoverBlock).ToList();
        int i=blocks.FindIndex(g=>g.Key==left), j=blocks.FindIndex(g=>g.Key==right);
        (blocks[i],blocks[j])=(blocks[j],blocks[i]);
        keys.Clear();
        foreach(var block in blocks) keys.AddRange(block);
    }

    internal static string Name(string key,bool zh)
    {
        if (key=="CPU.Fan" && SystemServices.FirmwareFans.ChannelOne) return zh ? "系统风扇 1" : "Fan 1";
        if (key=="CASE.Fan" && SystemServices.FirmwareFans.ChannelTwo) return zh ? "系统风扇 2" : "Fan 2";
        if (key=="CPU.Voltage" && SystemServices.HardwareMonitor.Instance?.SensorName(key)?.Contains("VID",StringComparison.OrdinalIgnoreCase)==true)
            return zh ? "CPU 电压 VID" : "CPU VID";
        var label=LanguageManager.T("Items."+key);
        if (!zh) return label;
        return key switch
        {
            "DISK.Read" => "磁盘读取", "DISK.Write" => "磁盘写入",
            "NET.Up" => "上传速度", "NET.Down" => "下载速度",
            "DASH.Time" => "系统时间", "DASH.IP" => "内网 IP",
            "DASH.Uptime" => "开机时长",
            _ when label.StartsWith("CPU") || label.StartsWith("GPU") => label.Insert(3," "),
            _ => label
        };
    }

    internal static string Compact(string key,bool zh) => key switch
    {
        "CPU.Fan" when SystemServices.FirmwareFans.ChannelOne => zh ? "风扇1" : "Fan1",
        "CASE.Fan" when SystemServices.FirmwareFans.ChannelTwo => zh ? "风扇2" : "Fan2",
        "CPU.Fan" => "CPU",
        "CPU.Pump" => zh ? "水泵" : "Pump",
        "GPU.Fan" => "GPU",
        "GPU.VRAM" => zh ? "显存" : "VRAM",
        "CASE.Fan" => zh ? "机箱" : "Case",
        "MOBO.Temp" => zh ? "主板" : "Board",
        "MEM.Load" => zh ? "内存" : "RAM",
        "DISK.Temp" => zh ? "磁盘" : "Disk",
        "DISK.Read" => zh ? "盘读" : "Read",
        "DISK.Write" => zh ? "盘写" : "Write",
        "NET.Up" => zh ? "上传" : "Up",
        "NET.Down" => zh ? "下载" : "Down",
        "DATA.DayUp" => zh ? "今↑" : "D↑",
        "DATA.DayDown" => zh ? "今↓" : "D↓",
        "FPS" => zh ? "帧率" : "Rate",
        _ when key.StartsWith("CPU.",StringComparison.Ordinal) => "CPU",
        _ when key.StartsWith("GPU.",StringComparison.Ordinal) => "GPU",
        _ when key.StartsWith("BAT.",StringComparison.Ordinal) => zh ? "电池" : "Bat",
        _ => key.Split('.')[0]
    };

    internal static bool Search(string key,string name,string query)
    {
        if (query.Length==0) return true;
        return key.Contains(query,StringComparison.OrdinalIgnoreCase) ||
            name.Replace(" ","").Contains(query,StringComparison.OrdinalIgnoreCase) ||
            (key=="FPS" && "帧数".Contains(query)) ||
            (key=="DASH.Uptime" && "已开机".Contains(query)) ||
            (key.StartsWith("NET.") && "网速".Contains(query)) ||
            (key.StartsWith("DATA.") && "流量".Contains(query));
    }
}
