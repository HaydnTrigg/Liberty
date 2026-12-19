using System;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static partial class Keyboard
{
    internal const int PreviousStateFlag = 0x40000000;

    private const int ExtendedKeyFlag = 0x01000000;

    private const uint TransitionFlag = 0x80000000;

    private const uint MapToScanCode = 0;

    private const uint KeepKeyboardState = 4;

    private static readonly bool[] s_down = new bool[256];

    public static bool IsDown(VirtualKey key) => (uint)key < s_down.Length && s_down[(int)key];

    public static char Character(VirtualKey key)
    {
        Span<byte> keys = stackalloc byte[256];
        Span<char> characters = stackalloc char[2];
        return GetKeyboardState(keys) &&
            ToUnicode((uint)key, ScanCode(key), keys, characters, characters.Length, KeepKeyboardState) == 1 ? characters[0] : '\0';
    }

    public static string KeyName(VirtualKey key, int size)
    {
        int scan = (int)ScanCode(key) << 16;
        if (scan == 0)
        {
            return "";
        }
        string name = key is VirtualKey.Up or VirtualKey.End or VirtualKey.Home or VirtualKey.Left or VirtualKey.Right or
            VirtualKey.Down or VirtualKey.Insert or VirtualKey.Delete or VirtualKey.Prior or VirtualKey.Next ? "" : KeyNameText(scan, size);
        return name.Length != 0 ? name : KeyNameText(scan | ExtendedKeyFlag, size);
    }

    public static void PostPress(nint window, VirtualKey key)
    {
        uint scan = ScanCode(key) << 16;
        User32.PostMessageW(window, WindowMessage.KeyDown, (nuint)key, (nint)(scan | 1));
        User32.PostMessageW(window, WindowMessage.KeyUp, (nuint)key, (nint)(scan | TransitionFlag | PreviousStateFlag | 1));
    }

    internal static void Press(VirtualKey key, bool down)
    {
        if ((uint)key < s_down.Length)
        {
            s_down[(int)key] = down;
        }
    }

    internal static void ReleaseAll() => Array.Clear(s_down);

    private static uint ScanCode(VirtualKey key) => MapVirtualKeyW((uint)key, MapToScanCode);

    private static string KeyNameText(int lParam, int size)
    {
        if (size <= 0)
        {
            return "";
        }
        Span<char> buffer = stackalloc char[size];
        int length = GetKeyNameTextW(lParam, buffer, size);
        return length > 0 ? new string(buffer[..length]) : "";
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetKeyboardState(Span<byte> keys);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyW(uint code, uint mapType);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int ToUnicode(uint virtualKey, uint scanCode, ReadOnlySpan<byte> keyState, Span<char> buffer, int size, uint flags);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetKeyNameTextW(int lParam, Span<char> buffer, int size);
}
