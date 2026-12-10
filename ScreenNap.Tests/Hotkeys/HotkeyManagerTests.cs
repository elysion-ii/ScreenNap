using System.Globalization;
using ScreenNap.Blackout;
using ScreenNap.Hotkeys;
using ScreenNap.Identify;
using ScreenNap.Monitors;
using ScreenNap.Native;
using ScreenNap.Tests.Blackout;
using ScreenNap.Tests.Identify;
using ScreenNap.Tests.TestDoubles;
using Xunit;

namespace ScreenNap.Tests.Hotkeys;

public sealed class HotkeyManagerTests
{
    private const uint Digit1 = WindowStyles.VK_0 + 1;
    private const uint Digit2 = WindowStyles.VK_0 + 2;
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");
    private static readonly IntPtr s_messageWindow = new(0x77);
    private static readonly MonitorInfo s_first = Monitor("DISPLAY1", 0);
    private static readonly MonitorInfo s_second = Monitor("DISPLAY2", 1920);

    private readonly FakeHotkeyApi _api = new();
    private readonly FakeBlackoutWindowFactory _windows = new();
    private readonly FakeIdentifyOverlays _overlays = new();
    private readonly FakeUserNotifier _notifier = new();
    private MonitorEnumeration _monitors = Enumerations.Complete(s_first, s_second);

    [Fact]
    [Trait("Requirement", "HK-1")]
    [Trait("Requirement", "HK-3")]
    internal void Register_AllAvailable_RegistersTheTenNonRepeatingCombinations()
    {
        HotkeyManager hotkeys = Hotkeys();

        hotkeys.Register(s_messageWindow);

        Assert.Equal(
            Enumerable.Range(0, 10).Select(digit => WindowStyles.VK_0 + (uint)digit).Order(),
            _api.Registered.Values.Select(hotkey => hotkey.VirtualKey).Order());
        Assert.All(_api.Registered.Values, hotkey => Assert.Equal(
            WindowStyles.MOD_CONTROL | WindowStyles.MOD_SHIFT | WindowStyles.MOD_ALT | WindowStyles.MOD_NOREPEAT,
            hotkey.Modifiers));
        Assert.Empty(_notifier.Messages);
    }

    [Fact]
    [Trait("Requirement", "HK-4")]
    [Trait("Requirement", "ERR-7")]
    internal void Register_SomeUnavailable_RegistersTheOthersAndNotifiesOnceListingTheUnavailable()
    {
        _api.KeysFailingRegistration.Add(Digit2);
        _api.KeysFailingRegistration.Add(WindowStyles.VK_0);
        HotkeyManager hotkeys = Hotkeys();
        using var log = new LogCapture();

        hotkeys.Register(s_messageWindow);

        Assert.Equal(8, _api.Registered.Count);
        Assert.Equal(["These hotkeys are unavailable: Ctrl+Shift+Alt+2, Ctrl+Shift+Alt+0"], _notifier.Messages);
        LogAssert.Logged(log, "WARN", $"Failed to register hotkey Ctrl+Shift+Alt+2 (Win32 error: {FakeHotkeyApi.FailureError})");

        hotkeys.HandleHotkey((int)_api.IdFor(1));
        Assert.Single(_windows.Windows);
    }

    [Fact]
    [Trait("Requirement", "ERR-10")]
    [Trait("Requirement", "LIFE-3")]
    internal void Unregister_Fails_LogsEachHotkeyWithoutANotification()
    {
        HotkeyManager hotkeys = Hotkeys();
        hotkeys.Register(s_messageWindow);
        _api.UnregistrationFails = true;
        using var log = new LogCapture();

        hotkeys.Unregister(s_messageWindow);

        Assert.Equal(10, log.Entries.Count(entry => entry.Level == "WARN" && entry.Message.StartsWith("Failed to unregister hotkey", StringComparison.Ordinal)));
        Assert.Empty(_notifier.Messages);
    }

    [Theory]
    [Trait("Requirement", "HK-2")]
    [InlineData(1, @"\\.\DISPLAY1")]
    [InlineData(2, @"\\.\DISPLAY2")]
    internal void HandleHotkey_DigitOfAMonitor_TogglesThatMonitor(int digit, string expectedPath)
    {
        HotkeyManager hotkeys = Registered();

        hotkeys.HandleHotkey((int)_api.IdFor(digit));

        Assert.Equal(expectedPath, Assert.Single(_windows.Windows).DevicePath);

        hotkeys.HandleHotkey((int)_api.IdFor(digit));
        Assert.False(_windows.Windows[0].IsOpen);
    }

    [Fact]
    [Trait("Requirement", "HK-2")]
    internal void HandleHotkey_DigitWithoutAMonitor_DoesNothing()
    {
        HotkeyManager hotkeys = Registered();

        hotkeys.HandleHotkey((int)_api.IdFor(3));

        Assert.Empty(_windows.Requests);
        Assert.Empty(_notifier.Messages);
    }

    // Rows: an incomplete reading, with the digit's monitor present or not, then a digit
    // whose monitor has an unknown identity
    [Theory]
    [Trait("Requirement", "HK-2")]
    [Trait("Requirement", "ERR-13")]
    [Trait("Requirement", "MON-9")]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(2, true)]
    internal void HandleHotkey_UncertainReading_ChangesNothingAndNotifies(int digit, bool unknownIdentity)
    {
        HotkeyManager hotkeys = Registered();
        _monitors = unknownIdentity
            ? Enumerations.Complete(s_first, MonitorInfo.WithUnknownIdentity(s_second.DevicePath, s_second.FriendlyName, s_second.Bounds, false))
            : new MonitorEnumeration([s_first], false);
        using var log = new LogCapture();

        hotkeys.HandleHotkey((int)_api.IdFor(digit));

        Assert.Empty(_windows.Requests);
        Assert.Equal(["ScreenNap cannot read the monitors right now. Try again in a moment."], _notifier.Messages);
        LogAssert.Logged(log, "ERROR", $"Hotkey Ctrl+Shift+Alt+{digit} ignored: the monitors could not be read reliably");
    }

    [Fact]
    [Trait("Requirement", "HK-2")]
    [Trait("Requirement", "MON-8")]
    internal void HandleHotkey_OtherMonitorOfUnknownIdentity_TogglesTheNamedMonitor()
    {
        HotkeyManager hotkeys = Registered();
        _monitors = Enumerations.Complete(s_first, MonitorInfo.WithUnknownIdentity(s_second.DevicePath, s_second.FriendlyName, s_second.Bounds, false));

        hotkeys.HandleHotkey((int)_api.IdFor(1));

        Assert.Equal(s_first.DevicePath, Assert.Single(_windows.Windows).DevicePath);
    }

    [Fact]
    [Trait("Requirement", "HK-5")]
    internal void HandleHotkey_SecondDigitWhileTheFirstIsHeld_IsIgnoredUntilTheFirstIsReleased()
    {
        HotkeyManager hotkeys = Registered();
        hotkeys.HandleHotkey((int)_api.IdFor(1));
        _api.KeysDown.Add(Digit1);
        using var log = new LogCapture();

        hotkeys.HandleHotkey((int)_api.IdFor(2));

        Assert.Single(_windows.Requests);
        LogAssert.Logged(log, "INFO", "Hotkey Ctrl+Shift+Alt+2 ignored while another digit is held");

        _api.KeysDown.Clear();
        hotkeys.HandleHotkey((int)_api.IdFor(2));
        Assert.Equal(2, _windows.Requests.Count);
    }

    [Fact]
    [Trait("Requirement", "HK-3")]
    [Trait("Requirement", "IDN-4")]
    internal void HandleHotkey_IdentifyDigit_TogglesTheOverlays()
    {
        HotkeyManager hotkeys = Registered();

        hotkeys.HandleHotkey((int)_api.IdFor(0));
        Assert.Equal(2, _overlays.Shown.Count);

        hotkeys.HandleHotkey((int)_api.IdFor(0));
        Assert.Equal(1, _overlays.DismissCalls);
    }

    private HotkeyManager Registered()
    {
        HotkeyManager hotkeys = Hotkeys();
        hotkeys.Register(s_messageWindow);
        return hotkeys;
    }

    private HotkeyManager Hotkeys()
    {
        var manager = new BlackoutManager(_windows, _notifier, s_english);
        var identifier = new MonitorIdentifier(_overlays, _notifier, () => _monitors, s_english);
        return new HotkeyManager(manager, identifier, _notifier, () => _monitors, _api, s_english);
    }

    private static MonitorInfo Monitor(string name, int left)
        => new($@"\\.\{name}", name, new RECT { Left = left, Right = left + 1920, Bottom = 1080 }, left == 0, MonitorIdentity.For(null, $"connection {name}"));
}
