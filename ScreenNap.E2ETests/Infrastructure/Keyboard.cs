using System.Runtime.InteropServices;

namespace ScreenNap.E2ETests.Infrastructure;

internal static class Keyboard
{
    internal const uint HotkeyModifiers = Win32.MOD_CONTROL | Win32.MOD_SHIFT | Win32.MOD_ALT;

    internal static void PressHotkey(int digit)
    {
        ushort digitKey = (ushort)(Win32.VK_0 + digit);
        Send(
        [
            Key(Win32.VK_CONTROL, false),
            Key(Win32.VK_SHIFT, false),
            Key(Win32.VK_MENU, false),
            Key(digitKey, false),
            Key(digitKey, true),
            Key(Win32.VK_MENU, true),
            Key(Win32.VK_SHIFT, true),
            Key(Win32.VK_CONTROL, true),
        ]);
    }

    // Holds Ctrl+Shift+Alt and the digit, which presses the digit's hotkey, until disposed
    internal static HeldHotkey HoldHotkey(int digit)
    {
        ushort digitKey = (ushort)(Win32.VK_0 + digit);
        Send([Key(Win32.VK_CONTROL, false), Key(Win32.VK_SHIFT, false), Key(Win32.VK_MENU, false), Key(digitKey, false)]);
        return new HeldHotkey(digitKey);
    }

    // Presses and releases one digit key; inside HoldHotkey it presses that digit's hotkey too
    internal static void TapDigit(int digit)
    {
        ushort digitKey = (ushort)(Win32.VK_0 + digit);
        Send([Key(digitKey, false), Key(digitKey, true)]);
    }

    private static void Send(INPUT[] inputs)
    {
        uint sent = Win32.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        if (sent != inputs.Length)
            throw new InvalidOperationException($"SendInput sent {sent} of {inputs.Length} key events (Win32 error: {Marshal.GetLastWin32Error()})");
    }

    internal sealed class HeldHotkey(ushort digitKey) : IDisposable
    {
        public void Dispose()
            => Send([Key(digitKey, true), Key(Win32.VK_MENU, true), Key(Win32.VK_SHIFT, true), Key(Win32.VK_CONTROL, true)]);
    }

    // Takes the digit's hotkey for the test, as another application holding it does, until released
    internal static TakenHotkey TakeHotkey(int digit, int id) => TakenHotkey.Take(digit, id);

    // A hotkey taken without a window belongs to the thread that took it, and only that thread
    // can release it; a test's own thread can change at every await, so a thread of its own
    // takes the hotkey and holds it until the release
    internal sealed class TakenHotkey : IDisposable
    {
        private readonly Thread _owner;
        private readonly ManualResetEventSlim _registered = new();
        private readonly ManualResetEventSlim _releaseRequested = new();
        private int _registrationError;
        private int _releaseError;
        private bool _released;

        private TakenHotkey(int digit, int id)
        {
            _owner = new Thread(() =>
            {
                if (!Win32.RegisterHotKey(IntPtr.Zero, id, HotkeyModifiers, (uint)(Win32.VK_0 + digit)))
                {
                    _registrationError = Marshal.GetLastWin32Error();
                    _registered.Set();
                    return;
                }
                _registered.Set();
                _releaseRequested.Wait();
                if (!Win32.UnregisterHotKey(IntPtr.Zero, id))
                    _releaseError = Marshal.GetLastWin32Error();
            })
            { IsBackground = true };
        }

        internal static TakenHotkey Take(int digit, int id)
        {
            var taken = new TakenHotkey(digit, id);
            taken._owner.Start();
            taken._registered.Wait();
            if (taken._registrationError == 0)
                return taken;

            int error = taken._registrationError;
            taken._owner.Join();
            taken.DisposeEvents();
            throw new InvalidOperationException($"The test could not take Ctrl+Shift+Alt+{digit} (Win32 error: {error})");
        }

        // False when Windows does not release it
        internal bool Release()
        {
            if (!_released)
            {
                _released = true;
                _releaseRequested.Set();
                _owner.Join();
            }
            return _releaseError == 0;
        }

        public void Dispose()
        {
            _ = Release();
            DisposeEvents();
        }

        private void DisposeEvents()
        {
            _registered.Dispose();
            _releaseRequested.Dispose();
        }
    }

    // A hotkey another process holds cannot be registered again; registering and releasing it probes that
    internal static bool HotkeyIsHeldElsewhere(int digit)
    {
        const int ProbeId = 0xB000;
        if (Win32.RegisterHotKey(IntPtr.Zero, ProbeId, HotkeyModifiers, (uint)(Win32.VK_0 + digit)))
        {
            if (!Win32.UnregisterHotKey(IntPtr.Zero, ProbeId))
                throw new InvalidOperationException($"UnregisterHotKey failed for the probe (Win32 error: {Marshal.GetLastWin32Error()})");
            return false;
        }

        int error = Marshal.GetLastWin32Error();
        if (error != Win32.ERROR_HOTKEY_ALREADY_REGISTERED)
            throw new InvalidOperationException($"RegisterHotKey failed for the probe (Win32 error: {error})");
        return true;
    }

    private static INPUT Key(ushort virtualKey, bool up) => new()
    {
        type = Win32.INPUT_KEYBOARD,
        u = new INPUTUNION { ki = new KEYBDINPUT { wVk = virtualKey, dwFlags = up ? Win32.KEYEVENTF_KEYUP : 0 } },
    };
}
