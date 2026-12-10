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
    internal static TakenHotkey TakeHotkey(int digit, int id)
    {
        if (!Win32.RegisterHotKey(IntPtr.Zero, id, HotkeyModifiers, (uint)(Win32.VK_0 + digit)))
            throw new InvalidOperationException($"The test could not take Ctrl+Shift+Alt+{digit} (Win32 error: {Marshal.GetLastWin32Error()})");
        return new TakenHotkey(id);
    }

    internal sealed class TakenHotkey(int id) : IDisposable
    {
        private bool _released;

        // False when Windows does not release it
        internal bool Release()
        {
            _released = true;
            return Win32.UnregisterHotKey(IntPtr.Zero, id);
        }

        public void Dispose()
        {
            if (!_released)
                _ = Release();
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
