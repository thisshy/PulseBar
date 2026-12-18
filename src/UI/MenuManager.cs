using LiteMonitor.src.Core;
using LiteMonitor.src.UI;

namespace LiteMonitor;

public static class MenuManager
{
    public static ContextMenuStrip Build(MainForm form, Settings cfg, UIController? ui, string? targetPage = null)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(LanguageManager.T("Menu.SettingsPanel"), Properties.Resources.Settings, (_, _) =>
        {
            if (Application.OpenForms.OfType<SettingsForm>().FirstOrDefault() is { } open)
            {
                if (targetPage != null) open.SwitchPage(targetPage);
                open.Activate();
                return;
            }
            using var settings = new SettingsForm(cfg, ui, form);
            if (targetPage != null) settings.SwitchPage(targetPage);
            settings.ShowDialog(form);
        });
        menu.Items.Add(LanguageManager.T("Menu.MonitorHistory"), Properties.Resources.MonitorHistory,
            (_, _) => ShowHistory(cfg));
        menu.Items.Add(LanguageManager.T("Menu.Traffic"), Properties.Resources.TrafficIcon,
            (_, _) => ShowTraffic(cfg));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(LanguageManager.T("Menu.Exit"), null, (_, _) => form.Close());
        return menu;
    }

    internal static void ShowHistory(Settings cfg) => ShowOnce(() => new HardwareTrendForm(cfg));
    internal static void ShowTraffic(Settings cfg) => ShowOnce(() => new TrafficHistoryForm(cfg));

    private static void ShowOnce<T>(Func<T> create) where T : Form
    {
        if (Application.OpenForms.OfType<T>().FirstOrDefault() is { } window)
        {
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }
        else create().Show();
    }
}
