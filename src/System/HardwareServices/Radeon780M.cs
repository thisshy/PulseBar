using System.Reflection;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace LiteMonitor.src.SystemServices;

// Layout specific to the Hawk Point 8845H in this laptop. Never guess offsets
// on an unknown firmware. Reuse LibreHardwareMonitor's existing PawnIO handle.
internal sealed class Radeon780M
{
    private const int TableBytes = 0xB00;
    private const uint Layout = 0x004C0009;
    private const int Rail = 35, GfxTemperature = 214, Core0 = 513, Cores = 8;
    private IHardware? cpu;
    private Action? refresh;
    private Func<int, long[]>? read;
    private long nextSample;
    private float? temperature, watts;
    private readonly Queue<float> residuals = new();
    internal static bool PowerEstimated { get; set; }

    private static object? Field(object instance, string name) =>
        instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(instance);

    private void Bind(IHardware processor)
    {
        cpu = processor;
        refresh = null;
        read = null;
        nextSample = 0;
        residuals.Clear();
        if (!processor.Name.Contains("8845H", StringComparison.OrdinalIgnoreCase) ||
            processor.GetType().Assembly.GetName().Version != new Version(0, 9, 6, 0) ||
            Field(processor, "_smu") is not object smu ||
            Field(smu, "_pmTableVersion") is not uint version || version != Layout ||
            Field(smu, "_ryzenSmu") is not object io) return;
        refresh = io.GetType().GetMethod("UpdatePmTable")?.CreateDelegate<Action>(io);
        read = io.GetType().GetMethod("ReadPmTable")?.CreateDelegate<Func<int, long[]>>(io);
    }

    internal float? Get(string key, IComputer computer, IHardware? gpu)
    {
        if (gpu?.HardwareType != HardwareType.GpuAmd ||
            !gpu.Name.Contains("780M", StringComparison.OrdinalIgnoreCase)) return null;
        var processor = computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        if (processor == null || !processor.Name.Contains("8845H", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            if (key=="GPU.Clock") return WindowsMetric(true);
            if (!ReferenceEquals(cpu, processor)) Bind(processor);
            if (Environment.TickCount64 >= nextSample)
            {
                nextSample = Environment.TickCount64 + 450;
                temperature = watts = null;
                if (read != null && refresh != null)
                {
                    refresh();
                    var data = read(TableBytes / sizeof(long));
                    if (data.Length == TableBytes / sizeof(long))
                        Sample(MemoryMarshal.Cast<long, float>(data.AsSpan()));
                }
            }
        }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e.Message); }
        if (key == "GPU.Power")
        {
            PowerEstimated = watts.HasValue;
            return watts;
        }
        return temperature ?? WindowsMetric(false);
    }

    private void Sample(ReadOnlySpan<float> pm)
    {
        if (pm[GfxTemperature] is not (> 0 and <= 115)) return;
        temperature = pm[GfxTemperature];
        // SVI telemetry measures the shared rail. Subtract CPU cores in the
        // same sample, not package power. A median suppresses short CPU spikes.
        if (pm[Rail] is not (> 0 and < 150)) return;
        float remaining = pm[Rail];
        for (int i = 0; i < Cores; ++i)
        {
            float core = pm[Core0 + i];
            if (core is not (>= 0 and < 80)) return;
            remaining -= core;
        }
        if (residuals.Count == 3) residuals.Dequeue();
        residuals.Enqueue(Math.Max(0, remaining));
        watts = residuals.Count == 3 ? residuals.Order().ElementAt(1) : residuals.Average();
    }

    // Fallback if firmware changes. WDDM power is in tenths of a percent, not watts.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Adapter
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        public uint Handle, LuidLow, LuidHigh, Source;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Query { public uint Handle, Type; public IntPtr Buffer; public uint Size; }
    [DllImport("gdi32.dll")] private static extern int D3DKMTOpenAdapterFromGdiDisplayName(ref Adapter a);
    [DllImport("gdi32.dll")] private static extern int D3DKMTQueryAdapterInfo(ref Query q);
    [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(ref uint handle);

    // WDDM NODE_PERFDATA on this AMD driver reports the graphics engine in MHz.
    // Other drivers may provide the documented Hz instead. Reject unknown scales.
    internal static float? ClockMHz(long raw) => raw switch
    {
        >= 50 and <= 4000 => raw,
        >= 50_000_000 and <= 4_000_000_000 => raw/1_000_000f,
        _ => null
    };

    private static float? WindowsMetric(bool clock)
    {
        foreach (var screen in Screen.AllScreens)
        {
            var a = new Adapter { Name = screen.DeviceName };
            if (D3DKMTOpenAdapterFromGdiDisplayName(ref a) != 0) continue;
            var q = new Query { Handle=a.Handle, Type=31, Size=28, Buffer=Marshal.AllocHGlobal(64) };
            try
            {
                // Only query the integrated adapter, never a virtual or discrete display.
                Marshal.Copy(Empty,0,q.Buffer,64);
                if (D3DKMTQueryAdapterInfo(ref q)!=0 || Marshal.ReadInt32(q.Buffer,4)!=0x1002 ||
                    Marshal.ReadInt32(q.Buffer,8)!=0x1900) continue;
                q.Type=clock ? 61u : 62u;
                q.Size=64;
                Marshal.Copy(Empty,0,q.Buffer,64);
                int rc=D3DKMTQueryAdapterInfo(ref q);
                if (clock && rc==unchecked((int)0xC000000D))
                {
                    // The older node structure stops before the trailing reserved field.
                    q.Size=56;
                    Marshal.Copy(Empty,0,q.Buffer,64);
                    rc=D3DKMTQueryAdapterInfo(ref q);
                }
                if (rc!=0) continue;
                if (clock) return ClockMHz(Marshal.ReadInt64(q.Buffer,8));
                float t=Marshal.ReadInt32(q.Buffer,56)/10f;
                if (t is > 0 and <=115) return t;
            }
            finally { Marshal.FreeHGlobal(q.Buffer); D3DKMTCloseAdapter(ref a.Handle); }
        }
        return null;
    }
    private static readonly byte[] Empty = new byte[64];
}
