using System.Management;

namespace LiteMonitor.src.SystemServices;

/// <summary>Read only fan RPM entries advertised by Lenovo's firmware. Do not infer a GPU or pump.</summary>
internal sealed class FirmwareFans : IDisposable
{
    private const uint FanOne = 0x04030001, FanTwo = 0x04030002;
    private ManagementObject? device;
    private readonly HashSet<uint> supported = new();
    private long next;
    private bool checkedDevice;
    private float? first, second;
    internal static bool ChannelOne { get; private set; }
    internal static bool ChannelTwo { get; private set; }

    private void Open()
    {
        checkedDevice=true;
        using var board=new ManagementObjectSearcher("root\\cimv2","SELECT Manufacturer FROM Win32_ComputerSystem");
        using var systems=board.Get();
        if (!systems.Cast<ManagementBaseObject>().Any(o=>string.Equals(o["Manufacturer"] as string,"LENOVO",StringComparison.OrdinalIgnoreCase))) return;
        using var capabilities=new ManagementObjectSearcher("root\\wmi","SELECT * FROM LENOVO_CAPABILITY_DATA_00");
        using var features=capabilities.Get();
        foreach (ManagementBaseObject feature in features)
        {
            uint id=Convert.ToUInt32(feature["IDs"]);
            if ((id==FanOne || id==FanTwo) && feature["Active"] is true) supported.Add(id);
        }
        if (supported.Count==0) return;
        using var query=new ManagementObjectSearcher("root\\wmi","SELECT * FROM LENOVO_OTHER_METHOD");
        using var devices=query.Get();
        device=devices.Cast<ManagementObject>().FirstOrDefault(d=>d["Active"] is true);
    }

    private float? Read(uint id)
    {
        if (device==null || !supported.Contains(id)) return null;
        using var input=device.GetMethodParameters("GetFeatureValue");
        input["IDs"]=id;
        using var result=device.InvokeMethod("GetFeatureValue",input,null);
        if (result?["value"]==null) return null;
        uint rpm=Convert.ToUInt32(result["value"]);
        return rpm<=15000 ? rpm : null;
    }

    // Runs on the regular hardware worker. Never query WMI from the UI paint loop.
    internal void Update(bool wantFirst,bool wantSecond)
    {
        if (!wantFirst) { first=null; ChannelOne=false; }
        if (!wantSecond) { second=null; ChannelTwo=false; }
        if ((!wantFirst && !wantSecond) || Environment.TickCount64<next) return;
        next=Environment.TickCount64+1900;
        try
        {
            if (!checkedDevice) Open();
            if (device==null) return;
            if (wantFirst) first=Read(FanOne);
            if (wantSecond) second=Read(FanTwo);
        }
        catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException
            or UnauthorizedAccessException or InvalidOperationException or ArgumentException or OverflowException)
        {
            first=second=null;
            next=Environment.TickCount64+30_000;
        }
        ChannelOne=first.HasValue;
        ChannelTwo=second.HasValue;
    }

    internal float? Get(string key) => key switch { "CPU.Fan"=>first, "CASE.Fan"=>second, _=>null };
    public void Dispose() => device?.Dispose();
}
