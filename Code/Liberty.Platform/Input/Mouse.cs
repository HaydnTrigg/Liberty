using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;
using Point = Liberty.Platform.Interop.Point;

namespace Liberty.Platform.Input;

public static class Mouse
{
    public const int WheelButton = 8;

    public const int ButtonCount = 5;

    private const int RawUnitsPerNotch = 120;

    private const int DoubleClickDistance = 4;

    private const uint RawInputCommand = 0x10000003;
    private const uint RawInputTypeMouse = 0;
    private const ushort GenericDesktopUsagePage = 1;
    private const ushort MouseUsage = 2;
    private const int AbsoluteRange = 65535;
    private const int NoClickPosition = -777;
    private const ushort MoveAbsolute = 0x01;
    private const ushort VirtualDesktop = 0x02;
    private const ushort WheelFlag = 0x0400;

    private static readonly bool s_testMode = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LIBERTY_TEST")) &&
        !Settings.Flag("Input", "RealMouse", false);
    private static readonly Queue<MouseEvent> s_events = new();
    private static readonly List<(int Button, bool Pressed, uint Time)> s_pendingButtons = [];
    private static readonly uint[] s_pressTimes = new uint[ButtonCount];
    private static readonly bool[] s_buttons = new bool[ButtonCount];

    private static GameWindow? s_window;

    private static GameWindow Window => s_window ?? throw new InvalidOperationException("The mouse has no window yet.");

    private static bool s_hasMouse;

    private static bool s_mouseGiven;
    private static bool s_cursorHidden;

    private static bool s_fullscreen;
    private static int s_screenWidth = GameWindow.DefaultWidth;
    private static int s_screenHeight = GameWindow.DefaultHeight;
    private static int s_x;
    private static int s_y;
    private static int s_wheelPosition;
    private static float s_fractionX;
    private static float s_fractionY;
    private static float s_fractionWheel;
    private static int s_wheel;
    private static long s_pendingX;
    private static long s_pendingY;
    private static int s_pendingWheel;
    private static Point? s_lastAbsolute;
    private static int s_lastClickX = NoClickPosition;
    private static int s_lastClickY = NoClickPosition;
    private static uint s_doubleClickTime;

    public static float Speed { private get; set; } = 1.0f;

    private static float MoveScale => s_screenWidth * 0.00125f * Speed;

    internal static void Attach(GameWindow gameWindow)
    {
        s_window = gameWindow;
        s_doubleClickTime = User32.GetDoubleClickTime();
        if (s_testMode)
        {
            return;
        }
        User32.RawInputDevice device = new() { UsagePage = GenericDesktopUsagePage, Usage = MouseUsage, Flags = 0, Target = gameWindow.Handle };
        if (!User32.RegisterRawInputDevices(device, 1, (uint)Marshal.SizeOf<User32.RawInputDevice>()))
        {
            Log.Error("The mouse's raw input could not be registered");
        }
    }

    public static void SetArea(bool areaActive, int width, int height, bool isFullscreen)
    {
        s_screenWidth = width;
        s_screenHeight = height;
        if (s_window == null)
        {
            return;
        }
        if (s_testMode)
        {
            s_fullscreen = isFullscreen;
            SetHasMouse(true);
            s_mouseGiven = true;
            return;
        }
        if (!areaActive)
        {
            SetHasMouse(false);
            s_mouseGiven = false;
            return;
        }
        if (isFullscreen || User32.GetForegroundWindow() == s_window.Handle)
        {
            s_fullscreen = isFullscreen;
            SetHasMouse(true);
            s_mouseGiven = true;
        }
    }

    public static MouseState Update()
    {
        if (!s_hasMouse)
        {
            s_wheel = 0;
            return State();
        }
        if (!s_testMode && s_window != null && User32.GetForegroundWindow() == s_window.Handle)
        {
            Confine();
        }

        int startX = s_x;
        int startY = s_y;
        int startWheel = s_wheelPosition;
        foreach ((int button, bool pressed, uint time) in s_pendingButtons)
        {
            if (pressed == s_buttons[button])
            {
                continue;
            }
            s_buttons[button] = pressed;
            s_events.Enqueue(new MouseEvent(false, button, pressed, pressed && IsDoubleClick(button, time)));
        }
        s_pendingButtons.Clear();

        Axis(ref s_x, ref s_fractionX, s_pendingX, MoveScale);
        Axis(ref s_y, ref s_fractionY, s_pendingY, MoveScale);
        Axis(ref s_wheelPosition, ref s_fractionWheel, s_pendingWheel, 1.0f / RawUnitsPerNotch);
        s_pendingX = 0;
        s_pendingY = 0;
        s_pendingWheel = 0;

        int movedX = s_x - startX;
        int movedY = s_y - startY;
        if (movedX != 0 || movedY != 0)
        {
            if (Clip(movedX, movedY))
            {
                SetHasMouse(false);
            }
            s_events.Enqueue(new MouseEvent(true, 0, false, false));
        }

        s_wheel = s_wheelPosition - startWheel;
        bool towardsUser = s_wheel < 0;
        for (int notch = Math.Abs(s_wheel); notch > 0; notch--)
        {
            s_events.Enqueue(new MouseEvent(false, WheelButton, towardsUser, false));
        }
        return State();
    }

    private static MouseState State() => new(s_x, s_y, s_wheel, s_buttons[0], s_buttons[1], s_buttons[2]);

    public static bool NextEvent(out MouseEvent mouseEvent) => s_events.TryDequeue(out mouseEvent);

    public static void Inject(int countsX, int countsY, int notches)
    {
        if (!s_hasMouse)
        {
            return;
        }
        s_pendingX += countsX;
        s_pendingY += countsY;
        s_pendingWheel += notches * RawUnitsPerNotch;
    }

    public static void InjectButton(int button, bool pressed)
    {
        if (s_hasMouse)
        {
            s_pendingButtons.Add((button, pressed, (uint)Environment.TickCount));
        }
    }

    internal static void OnFocus(bool focused)
    {
        if (s_window == null || s_testMode)
        {
            return;
        }
        SetHasMouse(focused);
        s_mouseGiven = focused;
    }

    internal static void OnSystemMove()
    {
        if (s_window != null && !s_testMode && s_mouseGiven && !s_hasMouse)
        {
            SetHasMouse(true);
        }
    }

    internal static void OnRawInput(nint handle)
    {
        if (s_window == null || s_testMode)
        {
            return;
        }
        uint size = (uint)Marshal.SizeOf<User32.RawMouseInput>();
        if (User32.GetRawInputData(handle, RawInputCommand, out User32.RawMouseInput input, ref size, (uint)Marshal.SizeOf<User32.RawInputHeader>()) == unchecked((uint)-1) ||
            input.Header.Type != RawInputTypeMouse || !s_hasMouse)
        {
            return;
        }

        User32.RawMouse mouse = input.Mouse;
        if ((mouse.Flags & MoveAbsolute) != 0)
        {
            bool desktop = (mouse.Flags & VirtualDesktop) != 0;
            int left = desktop ? User32.GetSystemMetrics(User32.MetricVirtualScreenLeft) : 0;
            int top = desktop ? User32.GetSystemMetrics(User32.MetricVirtualScreenTop) : 0;
            int width = User32.GetSystemMetrics(desktop ? User32.MetricVirtualScreenWidth : User32.MetricScreenWidth);
            int height = User32.GetSystemMetrics(desktop ? User32.MetricVirtualScreenHeight : User32.MetricScreenHeight);
            Point point = new() { X = left + (int)((long)mouse.LastX * width / AbsoluteRange), Y = top + (int)((long)mouse.LastY * height / AbsoluteRange) };
            if (s_lastAbsolute is Point last)
            {
                s_pendingX += point.X - last.X;
                s_pendingY += point.Y - last.Y;
            }
            s_lastAbsolute = point;
        }
        else
        {
            s_pendingX += mouse.LastX;
            s_pendingY += mouse.LastY;
        }

        uint time = (uint)User32.GetMessageTime();
        for (int button = 0; button < ButtonCount; button++)
        {
            int downFlag = 1 << (button * 2);
            if ((mouse.ButtonFlags & downFlag) != 0)
            {
                s_pendingButtons.Add((button, true, time));
            }
            if ((mouse.ButtonFlags & (downFlag << 1)) != 0)
            {
                s_pendingButtons.Add((button, false, time));
            }
        }
        if ((mouse.ButtonFlags & WheelFlag) != 0)
        {
            s_pendingWheel += mouse.ButtonData;
        }
    }

    private static void SetHasMouse(bool active)
    {
        s_pendingButtons.Clear();
        s_pendingX = 0;
        s_pendingY = 0;
        s_pendingWheel = 0;
        s_lastAbsolute = null;
        if (active)
        {
            if (s_hasMouse)
            {
                return;
            }
            s_hasMouse = true;
            s_fractionX = 0;
            s_fractionY = 0;
            if (!s_testMode && s_window != null && !s_fullscreen && s_screenWidth > 0 && s_screenHeight > 0)
            {
                if (User32.GetCursorPos(out Point point) && User32.ScreenToClient(s_window.Handle, ref point))
                {
                    (s_x, s_y) = WindowToGame(point);
                    s_wheelPosition = 0;
                }
            }
            s_x = Math.Clamp(s_x, 0, Math.Max(s_screenWidth - 1, 0));
            s_y = Math.Clamp(s_y, 0, Math.Max(s_screenHeight - 1, 0));
            if (!s_testMode)
            {
                Cursor.Show(false);
                s_cursorHidden = true;
                Confine();
            }
            return;
        }

        s_hasMouse = false;
        s_events.Clear();
        if (!s_testMode && s_cursorHidden && s_window != null)
        {
            User32.ReleaseCursorClip();
            Point point = GameToWindow(s_x, s_y);
            if (User32.ClientToScreen(s_window.Handle, ref point))
            {
                User32.SetCursorPos(point.X, point.Y);
            }
            Cursor.Show(true);
            s_cursorHidden = false;
        }
    }

    private static void Confine()
    {
        if (s_window == null)
        {
            return;
        }
        Rectangle area = s_window.RenderRectangle;
        Point topLeft = new() { X = area.Left, Y = area.Top };
        Point bottomRight = new() { X = area.Right, Y = area.Bottom };
        User32.ClientToScreen(s_window.Handle, ref topLeft);
        User32.ClientToScreen(s_window.Handle, ref bottomRight);
        Rect clip = new() { Left = topLeft.X, Top = topLeft.Y, Right = bottomRight.X, Bottom = bottomRight.Y };
        User32.ClipCursor(clip);
    }

    private static (int X, int Y) WindowToGame(Point point)
    {
        Rectangle area = Window.RenderRectangle;
        if (area.Width <= 0 || area.Height <= 0)
        {
            return (point.X, point.Y);
        }
        return ((int)Math.Floor((point.X - area.Left) * (double)s_screenWidth / area.Width),
            (int)Math.Floor((point.Y - area.Top) * (double)s_screenHeight / area.Height));
    }

    private static Point GameToWindow(int gameX, int gameY)
    {
        Rectangle area = Window.RenderRectangle;
        if (s_screenWidth <= 0 || s_screenHeight <= 0)
        {
            return new Point { X = gameX, Y = gameY };
        }
        return new Point
        {
            X = area.Left + (int)Math.Floor(gameX * (double)area.Width / s_screenWidth),
            Y = area.Top + (int)Math.Floor(gameY * (double)area.Height / s_screenHeight),
        };
    }

    private static void Axis(ref int position, ref float fraction, long counts, float factor)
    {
        float move = counts * factor + fraction;
        int whole = (int)move;
        fraction = move - whole;
        position += whole;
    }

    private static bool Clip(int movedX, int movedY)
    {
        bool outside = (movedX != 0 && (s_x < 0 || s_x >= s_screenWidth)) || (movedY != 0 && (s_y < 0 || s_y >= s_screenHeight));
        if (!s_fullscreen && !s_testMode)
        {
            return outside;
        }
        if (movedX != 0)
        {
            s_x = Clamp(s_x, s_screenWidth);
        }
        if (movedY != 0)
        {
            s_y = Clamp(s_y, s_screenHeight);
        }
        return false;
    }

    private static int Clamp(int position, int size) => position < 0 ? 0 : position >= size ? size - 1 : position;

    private static bool IsDoubleClick(int button, uint time)
    {
        uint elapsed = time > s_pressTimes[button] ? time - s_pressTimes[button] : 0;
        int distanceX = s_x - s_lastClickX;
        int distanceY = s_y - s_lastClickY;
        s_lastClickX = s_x;
        s_lastClickY = s_y;
        bool doubleClick = elapsed < s_doubleClickTime && Math.Abs(distanceX) <= DoubleClickDistance &&
            Math.Abs(distanceY) <= DoubleClickDistance;
        s_pressTimes[button] = doubleClick ? time - s_doubleClickTime : time;
        return doubleClick;
    }
}
