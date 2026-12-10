using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct Point
{
    public int X;
    public int Y;
}

[StructLayout(LayoutKind.Sequential)]
public struct Rect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

[StructLayout(LayoutKind.Sequential)]
public struct Message
{
    public nint Window;
    public uint Id;
    public nuint WParam;
    public nint LParam;
    public uint Time;
    public Point Point;
    public uint Private;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct WindowClass
{
    public uint Size;
    public uint Style;
    public delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> Procedure;
    public int ClassExtra;
    public int WindowExtra;
    public nint Instance;
    public nint Icon;
    public nint Cursor;
    public nint Background;
    public void* MenuName;
    public void* ClassName;
    public nint SmallIcon;
}

[StructLayout(LayoutKind.Sequential)]
public struct MonitorInfo
{
    public uint Size;
    public Rect Monitor;
    public Rect Work;
    public uint Flags;
}

public static unsafe partial class User32
{
    public const uint ClassDoubleClicks = 0x0008;
    public const int UseDefault = unchecked((int)0x80000000);
    public const int IdcArrow = 32512;
    public const int StyleIndex = -16;
    public const int ExtendedStyleIndex = -20;
    public const uint MonitorDefaultToNearest = 2;
    public const uint PeekNoRemove = 0;

    public const uint StylePopup = 0x80000000;
    public const uint StyleCaption = 0x00C00000;
    public const uint StyleSystemMenu = 0x00080000;
    public const uint StyleMinimizeBox = 0x00020000;
    public const uint StyleClipChildren = 0x02000000;

    public const uint SwpNoSize = 0x0001;
    public const uint SwpNoMove = 0x0002;
    public const uint SwpNoZOrder = 0x0004;
    public const uint SwpNoActivate = 0x0010;
    public const uint SwpFrameChanged = 0x0020;
    public const uint SwpNoCopyBits = 0x0100;

    public const int ShowHide = 0;
    public const int ShowNormal = 1;

    public static readonly nint Topmost = -1;
    public static readonly nint NotTopmost = -2;

    public static readonly nint DpiAwarenessPerMonitorV2 = -4;

    public const uint WmDestroy = 0x0002;
    public const uint WmClose = 0x0010;
    public const uint WmQuit = 0x0012;
    public const uint WmActivateApp = 0x001C;
    public const uint WmSetFocus = 0x0007;
    public const uint WmKillFocus = 0x0008;
    public const uint WmInput = 0x00FF;
    public const uint WmKeyDown = 0x0100;
    public const uint WmSysKeyDown = 0x0104;
    public const uint WmMouseMove = 0x0200;

    public const int MetricScreenWidth = 0;
    public const int MetricScreenHeight = 1;
    public const int MetricVirtualScreenLeft = 76;
    public const int MetricVirtualScreenTop = 77;
    public const int MetricVirtualScreenWidth = 78;
    public const int MetricVirtualScreenHeight = 79;

    [LibraryImport("user32.dll")]
    public static partial ushort RegisterClassExW(WindowClass* windowClass);

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial nint CreateWindowExW(uint extendedStyle, char* className, char* title, uint style, int x, int y,
        int width, int height, nint parent, nint menu, nint instance, void* parameter);

    [LibraryImport("user32.dll")]
    public static partial nint DefWindowProcW(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    public static partial int DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    public static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll")]
    public static partial int PeekMessageW(Message* message, nint window, uint first, uint last, uint remove);

    [LibraryImport("user32.dll")]
    public static partial int GetMessageW(Message* message, nint window, uint first, uint last);

    [LibraryImport("user32.dll")]
    public static partial int TranslateMessage(Message* message);

    [LibraryImport("user32.dll")]
    public static partial nint DispatchMessageW(Message* message);

    [LibraryImport("user32.dll")]
    public static partial int GetWindowLongW(nint window, int index);

    [LibraryImport("user32.dll")]
    public static partial int SetWindowLongW(nint window, int index, int value);

    [LibraryImport("user32.dll")]
    public static partial int SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    public static partial int ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    public static partial int InvalidateRect(nint window, Rect* rectangle, int erase);

    [LibraryImport("user32.dll")]
    public static partial int GetClientRect(nint window, Rect* rectangle);

    [LibraryImport("user32.dll")]
    public static partial nint GetMenu(nint window);

    [LibraryImport("user32.dll")]
    public static partial int AdjustWindowRectExForDpi(Rect* rectangle, uint style, int menu, uint extendedStyle, uint dpi);

    [LibraryImport("user32.dll")]
    public static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    public static partial uint GetDpiForSystem();

    [LibraryImport("user32.dll")]
    public static partial nint MonitorFromWindow(nint window, uint flags);

    [LibraryImport("user32.dll")]
    public static partial int GetMonitorInfoW(nint monitor, MonitorInfo* info);

    [LibraryImport("user32.dll")]
    public static partial int ShowCursor(int show);

    [LibraryImport("user32.dll")]
    public static partial int ClipCursor(Rect* rectangle);

    [LibraryImport("user32.dll")]
    public static partial nint LoadCursorW(nint instance, nint name);

    [LibraryImport("user32.dll")]
    public static partial int SetProcessDpiAwarenessContext(nint context);

    [LibraryImport("user32.dll")]
    public static partial int RegisterRawInputDevices(RawInputDevice* devices, uint count, uint size);

    [LibraryImport("user32.dll")]
    public static partial uint GetRawInputData(nint rawInput, uint command, void* data, uint* size, uint headerSize);

    [LibraryImport("user32.dll")]
    public static partial int GetMessageTime();

    [LibraryImport("user32.dll")]
    public static partial uint GetDoubleClickTime();

    [LibraryImport("user32.dll")]
    public static partial int GetCursorPos(Point* point);

    [LibraryImport("user32.dll")]
    public static partial int SetCursorPos(int x, int y);

    [LibraryImport("user32.dll")]
    public static partial int ScreenToClient(nint window, Point* point);

    [LibraryImport("user32.dll")]
    public static partial int ClientToScreen(nint window, Point* point);

    [LibraryImport("user32.dll")]
    public static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    public static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    public static partial int GetClientRect(nint window, out Rect rectangle);

    [LibraryImport("user32.dll")]
    public static partial int PostMessageW(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    public static partial nint SendMessageW(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int SetWindowTextW(nint window, string text);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int MessageBoxW(nint owner, string text, string caption, uint type);

    [LibraryImport("user32.dll")]
    public static partial int EnableWindow(nint window, int enable);

    [LibraryImport("user32.dll")]
    public static partial nint GetDlgItem(nint dialog, int id);

    [LibraryImport("user32.dll")]
    public static partial int EndDialog(nint dialog, nint result);

    [LibraryImport("user32.dll")]
    public static partial nint DialogBoxIndirectParamW(nint instance, byte* template, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> procedure, nint parameter);

    [LibraryImport("user32.dll")]
    public static partial nint LoadIconW(nint instance, nint name);

    [LibraryImport("user32.dll")]
    public static partial nint SetCursor(nint cursor);

    [LibraryImport("user32.dll")]
    public static partial nint GetCursor();

    [LibraryImport("user32.dll")]
    public static partial short GetKeyState(int virtualKey);

    [LibraryImport("user32.dll")]
    public static partial int GetKeyboardState(byte* keys);

    [LibraryImport("user32.dll")]
    public static partial uint MapVirtualKeyW(uint code, uint mapType);

    [LibraryImport("user32.dll")]
    public static partial int ToUnicode(uint virtualKey, uint scanCode, byte* keyState, char* buffer, int size, uint flags);

    [LibraryImport("user32.dll")]
    public static partial int GetKeyNameTextW(int lParam, char* buffer, int size);

    public const uint QueueAllInput = 0x04FF;

    [LibraryImport("user32.dll")]
    public static partial uint MsgWaitForMultipleObjects(uint count, nint* handles, int waitAll, uint milliseconds, uint wakeMask);
}

[StructLayout(LayoutKind.Sequential)]
public struct RawInputDevice
{
    public ushort UsagePage;
    public ushort Usage;
    public uint Flags;
    public nint Target;
}

[StructLayout(LayoutKind.Sequential)]
public struct RawInputHeader
{
    public uint Type;
    public uint Size;
    public nint Device;
    public nuint WParam;
}

[StructLayout(LayoutKind.Sequential)]
public struct RawMouse
{
    public ushort Flags;
    private readonly ushort alignment;
    public ushort ButtonFlags;
    public short ButtonData;
    public uint RawButtons;
    public int LastX;
    public int LastY;
    public uint ExtraInformation;
}

[StructLayout(LayoutKind.Sequential)]
public struct RawMouseInput
{
    public RawInputHeader Header;
    public RawMouse Mouse;
}
