using System.Diagnostics;
using ScreenNap.E2ETests.Infrastructure;
using Xunit;

namespace ScreenNap.E2ETests;

public sealed class DisplayChangeTests
{
    private const int BurstLength = 3;
    private static readonly TimeSpan s_burstInterval = TimeSpan.FromMilliseconds(100);
    // How long ScreenNap waits after the last change (specification DISP-1)
    private static readonly TimeSpan s_debounce = TimeSpan.FromMilliseconds(500);

    public DisplayChangeTests() => TestAssets.RequireNoRunningScreenNap();

    [Fact]
    [Trait("Requirement", "DISP-1")]
    internal async Task DisplayChange_Burst_ReconcilesOnceAfterTheBurstSettles()
    {
        using ScreenNapApp app = ScreenNapApp.Start();

        Stopwatch sinceLastChange = new();
        for (int i = 0; i < BurstLength; i++)
        {
            app.Post(Win32.WM_DISPLAYCHANGE, 0, 0);
            sinceLastChange.Restart();
            Thread.Sleep(s_burstInterval);
        }
        await app.WaitForLogAsync(LogEntries.DisplayChangeDebounced);
        TimeSpan settled = sinceLastChange.Elapsed;

        // A later single change is reconciled after anything the burst could still have queued
        app.Post(Win32.WM_DISPLAYCHANGE, 0, 0);
        await Wait.UntilAsync(async token => await DebouncedCountAsync(app, token) >= 2, TimeSpan.FromSeconds(10), "the single change is reconciled");

        Assert.Equal(2, await DebouncedCountAsync(app));
        Assert.True(settled >= s_debounce, $"Reconciliation ran {settled.TotalMilliseconds:0}ms after the last change");
    }

    private static async Task<int> DebouncedCountAsync(ScreenNapApp app, CancellationToken cancellationToken = default)
        => (await app.LogLinesAsync(cancellationToken)).Count(line => line.EndsWith(LogEntries.DisplayChangeDebounced, StringComparison.Ordinal));

    [Fact]
    [Trait("Requirement", "DISP-6")]
    [Trait("Requirement", "INV-2")]
    internal async Task DisplayChange_LiveBlackout_KeepsExactlyOneBlackout()
    {
        using ScreenNapApp app = ScreenNapApp.Start();
        app.Select(ScreenNapApp.MonitorCommandBase);
        app.WaitForBlackoutCount(1);

        app.Post(Win32.WM_DISPLAYCHANGE, 0, 0);
        await app.WaitForLogAsync(LogEntries.DisplayChangeDebounced);
        app.OpenMenu();

        Assert.Single(app.BlackoutWindows());
    }
}
