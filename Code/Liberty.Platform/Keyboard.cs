using System;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class Keyboard
{
    public const int KeyDownState = 0x8000;

    public const uint ExtendedKeyFlag = 0x01000000;

    public const uint PreviousStateFlag = 0x40000000;

    public const uint TransitionFlag = 0x80000000;

    public static short GetKeyState(int virtualKey) => User32.GetKeyState(virtualKey);

    public static bool GetKeyboardState(Span<byte> keys) => User32.GetKeyboardState(keys);

    public static uint MapVirtualKey(uint code, uint mapType) => User32.MapVirtualKeyW(code, mapType);

    public static int ToUnicode(uint virtualKey, uint scanCode, ReadOnlySpan<byte> keyState, Span<char> buffer, uint flags) =>
        User32.ToUnicode(virtualKey, scanCode, keyState, buffer, flags);

    public static string GetKeyNameText(int lParam, int size) => User32.GetKeyNameText(lParam, size);
}
