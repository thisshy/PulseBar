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
    private bool? hasStatus;
    private float? first, second;
    internal static bool ChannelOne { get; private set; }
    internal static bool ChannelTwo { get; private set; }

    private void Open()
    {
        checkedDevice=true;
        hasStatus=null;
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

    // A successful invocation can report a stationary fan. Missing data is never zero.
    internal static float? Decode(object? value, bool success=true) =>
        success && value is uint rpm && rpm<=15_000 ? rpm : null;

    private float? Read(uint id)
    {
        if (device==null || !supported.Contains(id)) return null;
        using var input=device.GetMethodParameters("GetFeatureValue");
        input["IDs"]=id;
        using var result=device.InvokeMethod("GetFeatureValue",input,null);
        if (result==null) return null;
        // Some System.Management providers expose only "value". Indexing the absent
        // ReturnValue throws ManagementException, even after a successful call.
        hasStatus ??= result.Properties.Cast<PropertyData>().Any(p =>
            p.Name.Equals("ReturnValue",StringComparison.OrdinalIgnoreCase));
        return Decode(result["value"], !hasStatus.Value || result["ReturnValue"] is true);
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
            ChannelOne=wantFirst && supported.Contains(FanOne);
            ChannelTwo=wantSecond && supported.Contains(FanTwo);
            if (device==null)
            {
                if (supported.Count>0) RetryLater();
                return;
            }
            first=wantFirst ? Read(FanOne) : null;
            second=wantSecond ? Read(FanTwo) : null;
        }
        catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException
            or UnauthorizedAccessException or InvalidOperationException or ArgumentException or OverflowException)
        {
            first=second=null;
            if (e is not ManagementException { ErrorCode: ManagementStatus.InvalidClass or ManagementStatus.InvalidNamespace }
                && e is not UnauthorizedAccessException) RetryLater();
        }
    }

    private void RetryLater()
    {
        device?.Dispose();
        device=null;
        supported.Clear();
        checkedDevice=false;
        next=Environment.TickCount64+30_000;
    }

    internal float? Get(string key) => key switch { "CPU.Fan"=>first, "CASE.Fan"=>second, _=>null };
    public void Dispose() => device?.Dispose();
}
