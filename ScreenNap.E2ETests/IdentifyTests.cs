using System.Diagnostics;
using ScreenNap.E2ETests.Infrastructure;
using Xunit;

namespace ScreenNap.E2ETests;

public sealed class IdentifyTests
{
    private const int BaseOverlayWidth = 200;
    private const int BaseOverlayHeight = 150;
    private const uint DefaultDpi = 96;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);
    // When the overlays close themselves (specification IDN-3)
    private static readonly TimeSpan s_closingDelay = TimeSpan.FromSeconds(3);
    // The blackout's topmost restoration (specification WIN-3); watching for two of them shows
    // the overlay stays above the blackout, and both fall before the overlays close
    private static readonly TimeSpan s_blackoutTopmostInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_watchedFor = (2 * s_blackoutTopmostInterval) + TimeSpan.FromMilliseconds(200);
    // How often the window at the overlay's center is read
    private static readonly TimeSpan s_sampleInterval = TimeSpan.FromMilliseconds(10);
    // A state that lasts no longer than one screen refresh is never seen
    private static readonly TimeSpan s_screenRefresh = TimeSpan.FromMilliseconds(50);

    public IdentifyTests() => TestAssets.RequireNoRunningScreenNap();

    [Fact]
    [Trait("Requirement", "HK-3")]
    [Trait("Requirement", "IDN-1")]
    [Trait("Requirement", "IDN-2")]
    [Trait("Requirement", "IDN-3")]
    [Trait("Requirement", "NFR-3")]
    internal void IdentifyHotkey_NoOverlay_ShowsACenteredOverlayOnEachMonitorThenClosesThem()
    {
        using ScreenNapApp app = ScreenNapApp.Start();
        IReadOnlyList<RECT> monitors = app.Monitors();
        IntPtr foregroundBefore = Win32.GetForegroundWindow();

        // The closing timer starts after the press, so the overlays close no sooner than this measures
        Stopwatch sincePress = Stopwatch.StartNew();
        Keyboard.PressHotkey(0);
        Wait.Until(() => app.Overlays().Count == monitors.Count, s_timeout, "an overlay shows on every monitor");

        IReadOnlyList<RECT> overlays = app.Overlays().Select(window => app.Measure(() => Desktop.Bounds(window))).ToList();
        foreach (RECT monitor in monitors)
        {
            uint dpi = app.Measure(() => Desktop.MonitorDpi(monitor));
            int width = Scaled(BaseOverlayWidth, dpi);
            int height = Scaled(BaseOverlayHeight, dpi);
            int expectedLeft = monitor.Left + (monitor.Width - width) / 2;
            int expectedTop = monitor.Top + (monitor.Height - height) / 2;
            Assert.Contains(overlays, overlay =>
                overlay.Left == expectedLeft && overlay.Top == expectedTop
                && overlay.Width == width && overlay.Height == height);
        }
        Assert.All(app.Overlays(), window =>
        {
            long style = Desktop.ExtendedStyle(window);
            Assert.NotEqual(0, style & Win32.WS_EX_TOPMOST);
            Assert.NotEqual(0, style & Win32.WS_EX_TOOLWINDOW);
            Assert.NotEqual(0, style & Win32.WS_EX_NOACTIVATE);
        });
        Assert.Equal(foregroundBefore, Win32.GetForegroundWindow());

        Wait.Until(() => app.Overlays().Count == 0, s_timeout, "the overlays close by themselves");
        Assert.True(sincePress.Elapsed >= s_closingDelay, $"The overlays closed {sincePress.Elapsed.TotalSeconds:0.0}s after the press, before {s_closingDelay.TotalSeconds:0}s");
    }

    private static int Scaled(int value, uint dpi) => (int)(((long)value * dpi + DefaultDpi / 2) / DefaultDpi);

    [Fact]
    [Trait("Requirement", "IDN-4")]
    internal void IdentifyHotkey_WhileOverlaysShow_ClosesThemImmediately()
    {
        using ScreenNapApp app = ScreenNapApp.Start();
        Keyboard.PressHotkey(0);
        Wait.Until(() => app.Overlays().Count > 0, s_timeout, "the overlays show");
        Stopwatch pressed = Stopwatch.StartNew();

        Keyboard.PressHotkey(0);

        Wait.Until(() => app.Overlays().Count == 0, s_timeout, "the overlays close");
        Assert.True(pressed.Elapsed < TimeSpan.FromSeconds(2), $"The overlays closed only after {pressed.Elapsed.TotalSeconds:0.0}s");
    }

    [Fact]
    [Trait("Requirement", "IDN-7")]
    internal void IdentifyHotkey_OverABlackout_KeepsTheOverlayAboveIt()
    {
        using ScreenNapApp app = ScreenNapApp.Start();
        RECT monitor = app.Monitors()[0];
        app.Select(ScreenNapApp.MonitorCommandBase);
        IntPtr blackout = app.WaitForBlackoutCovering(monitor);

        Keyboard.PressHotkey(0);
        Wait.Until(() => app.Overlays().Count > 0, s_timeout, "the overlays show");
        IntPtr overlay = app.Overlays().Single(window => Covers(monitor, app.Measure(() => Desktop.Bounds(window))));
        RECT bounds = app.Measure(() => Desktop.Bounds(overlay));
        int x = bounds.Left + (bounds.Width / 2);
        int y = bounds.Top + (bounds.Height / 2);

        Stopwatch watched = Stopwatch.StartNew();
        while (watched.Elapsed < s_watchedFor)
        {
            if (app.Measure(() => Desktop.WindowAt(x, y)) != overlay)
                Wait.Until(() => app.Measure(() => Desktop.WindowAt(x, y)) == overlay, s_screenRefresh, "the overlay is back above the blackout within one screen refresh");
            Thread.Sleep(s_sampleInterval);
        }
        Assert.Equal([blackout], app.BlackoutWindows());
        Assert.Contains(overlay, app.Overlays());
    }

    private static bool Covers(RECT monitor, RECT window)
        => window.Left >= monitor.Left && window.Right <= monitor.Right && window.Top >= monitor.Top && window.Bottom <= monitor.Bottom;
}
