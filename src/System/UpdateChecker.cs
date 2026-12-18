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
            MessageBox.Show($"LiteMonitor {GetCurrentVersion()}\n私有定制版，更新由 thisshy/LiteMonitor-780M 维护。\nGPWR 前的 ≈ 表示核显功耗估算值。", "LiteMonitor");
        return Task.CompletedTask;
    }

    public static string? PreUpdateUpdater(string zipPath) => null;
}
