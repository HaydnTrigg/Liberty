using System;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static unsafe class Keyboard
{
    public static short GetKeyState(int virtualKey) => User32.GetKeyState(virtualKey);

    public static bool GetKeyboardState(Span<byte> keys)
    {
        if (keys.Length < 256)
        {
            throw new ArgumentException("256 bytes", nameof(keys));
        }
        fixed (byte* state = keys)
        {
            return User32.GetKeyboardState(state) != 0;
        }
    }

    public static uint MapVirtualKey(uint code, uint mapType) => User32.MapVirtualKeyW(code, mapType);

    public static int ToUnicode(uint virtualKey, uint scanCode, ReadOnlySpan<byte> keyState, Span<char> buffer, uint flags)
    {
        if (keyState.Length < 256)
        {
            throw new ArgumentException("256 bytes", nameof(keyState));
        }
        fixed (byte* state = keyState)
        fixed (char* characters = buffer)
        {
            return User32.ToUnicode(virtualKey, scanCode, state, characters, buffer.Length, flags);
        }
    }

    public static string GetKeyNameText(int lParam, int size)
    {
        if (size <= 0)
        {
            return "";
        }
        char* buffer = stackalloc char[size];
        int length = User32.GetKeyNameTextW(lParam, buffer, size);
        return length > 0 ? new string(buffer, 0, length) : "";
    }
}
