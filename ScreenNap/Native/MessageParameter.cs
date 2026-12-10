namespace ScreenNap.Native;

// The 16-bit parts Windows packs into a message's wParam or lParam (LOWORD, GET_X_LPARAM,
// GET_Y_LPARAM)
internal static class MessageParameter
{
    internal static uint LowWord(nint value) => (uint)(value & 0xFFFF);

    internal static uint LowWord(nuint value) => (uint)(value & 0xFFFF);

    // The coordinates of a mouse message are signed: a point left of or above the window is negative
    internal static int SignedLowWord(nint value) => (short)(value & 0xFFFF);

    internal static int SignedHighWord(nint value) => (short)((value >> 16) & 0xFFFF);
}
