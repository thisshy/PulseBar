using System.Reflection;

namespace LiteMonitor;

public static class UpdateChecker
{
    public static (string latest, string changelog, string releaseDate)? LatestVersionInfo => null;
    public static bool IsUpdateFound => false;
    public static string GetCurrentVersion() =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? Application.ProductVersion;

    public static Task CheckAsync(bool showMessage = false)
    {
        if (showMessage)
            MessageBox.Show($"PulseBar {GetCurrentVersion()}\n由 thisshy/PulseBar 维护。\n功耗前的 ≈ 表示估算值。", "PulseBar");
        return Task.CompletedTask;
    }

    public static string? PreUpdateUpdater(string zipPath) => null;
}
