using System.Globalization;
using ScreenNap.Resources;

namespace ScreenNap.Notifications;

internal static class FailureNotices
{
    private const string ListSeparator = ", ";

    internal static string BlackoutNotCreated(string monitorName, CultureInfo culture)
#pragma warning disable CA1863 // format string is a culture-dependent resource; caching CompositeFormat would pin one culture
        => string.Format(culture, Strings.NotifyBlackoutNotCreated(culture), monitorName);
#pragma warning restore CA1863

    internal static string BlackoutNotClosed(string monitorName, CultureInfo culture)
#pragma warning disable CA1863 // format string is a culture-dependent resource; caching CompositeFormat would pin one culture
        => string.Format(culture, Strings.NotifyBlackoutNotClosed(culture), monitorName);
#pragma warning restore CA1863

    internal static string ReleaseAllIncomplete(int remaining, CultureInfo culture)
#pragma warning disable CA1863 // format string is a culture-dependent resource; caching CompositeFormat would pin one culture
        => string.Format(culture, Strings.NotifyReleaseAllIncomplete(culture), remaining);
#pragma warning restore CA1863

    internal static string BlackoutNotRestored(string monitorName, CultureInfo culture)
#pragma warning disable CA1863 // format string is a culture-dependent resource; caching CompositeFormat would pin one culture
        => string.Format(culture, Strings.NotifyBlackoutNotRestored(culture), monitorName);
#pragma warning restore CA1863

    internal static string HotkeysUnavailable(IReadOnlyList<string> combinations, CultureInfo culture)
#pragma warning disable CA1863 // format string is a culture-dependent resource; caching CompositeFormat would pin one culture
        => string.Format(culture, Strings.NotifyHotkeysUnavailable(culture), string.Join(ListSeparator, combinations));
#pragma warning restore CA1863

    // Specification ERR-13
    internal static string MonitorsUnreadable(CultureInfo culture) => Strings.NotifyMonitorsUnreadable(culture);

    // Specification ERR-14
    internal static string MenuNotOpened(CultureInfo culture) => Strings.NotifyMenuNotOpened(culture);

    internal static string OverlaysNotCreated(IReadOnlyList<int> monitorNumbers, CultureInfo culture)
    {
        string numbers = string.Join(ListSeparator, monitorNumbers.Select(number => number.ToString(CultureInfo.InvariantCulture)));
#pragma warning disable CA1863 // format string is a culture-dependent resource; caching CompositeFormat would pin one culture
        return string.Format(culture, Strings.NotifyOverlaysNotCreated(culture), numbers);
#pragma warning restore CA1863
    }
}
