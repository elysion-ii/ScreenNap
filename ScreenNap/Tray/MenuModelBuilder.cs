using System.Globalization;
using ScreenNap.Monitors;
using ScreenNap.Resources;

namespace ScreenNap.Tray;

internal static class MenuModelBuilder
{
    internal static IReadOnlyList<MenuItem> Build(
        MonitorEnumeration enumeration,
        IReadOnlySet<string> activeDevicePaths,
        int liveBlackoutCount,
        string versionText,
        CultureInfo culture)
    {
        var items = new List<MenuItem>
        {
            MenuItem.Command(MenuCommandIds.None, versionText, disabled: true),
            MenuItem.Separator
        };

        IReadOnlyList<MonitorInfo> monitors = enumeration.Monitors;
        for (int i = 0; i < monitors.Count; i++)
        {
            MonitorInfo monitor = monitors[i];
            bool isActive = activeDevicePaths.Contains(monitor.DevicePath);
            // ScreenNap cannot tell whether a blackout covers a monitor of unknown identity (MENU-10)
            items.Add(MenuItem.Command(
                MenuCommandIds.MonitorBase + i,
                MonitorMenuLabel.Build(monitor, i + 1, isActive, culture),
                isChecked: isActive,
                disabled: monitor.IdentityUnknown));
        }

        // The user sees why a monitor is missing or disabled, and what to do (MENU-11)
        if (!enumeration.IsCertain)
        {
            AddSeparator(items);
            items.Add(MenuItem.Command(MenuCommandIds.None, Strings.MenuMonitorsUnreadable(culture), disabled: true));
        }

        // A live blackout counts even when its monitor is missing from the enumeration (MON-6)
        if (liveBlackoutCount > 0)
        {
            AddSeparator(items);
            items.Add(MenuItem.Command(MenuCommandIds.ReleaseAll, Strings.MenuReleaseAll(culture)));
        }

        AddSeparator(items);
        items.Add(MenuItem.Command(MenuCommandIds.Exit, Strings.MenuExit(culture)));
        return items;
    }

    // Never two separators in a row (specification MENU-2)
    private static void AddSeparator(List<MenuItem> items)
    {
        if (!items[^1].IsSeparator)
            items.Add(MenuItem.Separator);
    }
}
