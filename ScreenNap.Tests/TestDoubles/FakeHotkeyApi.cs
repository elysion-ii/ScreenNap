using ScreenNap.Hotkeys;

namespace ScreenNap.Tests.TestDoubles;

// Stands in for global hotkey registration so a test never takes a real hotkey: it records
// what is registered with which modifiers, fails the registrations and unregistrations a
// test names, and reports the keys a test holds down
internal sealed class FakeHotkeyApi : IHotkeyApi
{
    internal const int FailureError = 1409;

    public int LastError { get; private set; }

    // The virtual key and modifiers of each registered hotkey, by hotkey ID
    internal Dictionary<int, (uint VirtualKey, uint Modifiers)> Registered { get; } = [];
    // The virtual keys whose registration, or unregistration, fails
    internal HashSet<uint> KeysFailingRegistration { get; } = [];
    internal bool UnregistrationFails { get; set; }
    internal HashSet<uint> KeysDown { get; } = [];

    public bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey)
    {
        if (KeysFailingRegistration.Contains(virtualKey))
        {
            LastError = FailureError;
            return false;
        }
        return Registered.TryAdd(id, (virtualKey, modifiers));
    }

    public bool UnregisterHotKey(IntPtr hwnd, int id)
    {
        if (UnregistrationFails)
        {
            LastError = FailureError;
            return false;
        }
        return Registered.Remove(id);
    }

    // The ID ScreenNap registered for the hotkey of a digit, as WM_HOTKEY carries it
    internal nuint IdFor(int digit) => (nuint)Registered.Single(hotkey => hotkey.Value.VirtualKey == '0' + (uint)digit).Key;

    public bool IsKeyDown(uint virtualKey) => KeysDown.Contains(virtualKey);
}
