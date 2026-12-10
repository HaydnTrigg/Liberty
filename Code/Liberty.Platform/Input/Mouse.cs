using System;
using System.Collections.Generic;
using System.Drawing;
using Liberty.Platform.Interop;
using Point = Liberty.Platform.Interop.Point;

namespace Liberty.Platform.Input;

public readonly struct MouseState(int x, int y, int wheel, int buttons)
{
    public readonly int X = x;

    public readonly int Y = y;

    public readonly int Wheel = wheel;

    public readonly int Buttons = buttons;
}

public readonly struct MouseEvent(bool moved, int button, bool pressed, bool doubleClick)
{
    public readonly bool Moved = moved;

    public readonly int Button = button;

    public readonly bool Pressed = pressed;

    public readonly bool DoubleClick = doubleClick;
}

public static unsafe class Mouse
{
    public const int WheelButton = 8;

    public const int ButtonCount = 5;

    private const int RawUnitsPerNotch = 120;

    private const int DoubleClickDistance = 4;

    private const uint RawInputCommand = 0x10000003;
    private const ushort MoveAbsolute = 0x01;
    private const ushort VirtualDesktop = 0x02;
    private const ushort WheelFlag = 0x0400;

    private static readonly Queue<MouseEvent> Events = new();
    private static readonly List<(int Button, bool Pressed, uint Time)> PendingButtons = [];
    private static readonly uint[] PressTimes = new uint[ButtonCount];

    private static GameWindow? window;
    private static bool active;
    private static bool taken;
    private static bool cursorHidden;
    private static bool fullscreen;
    private static int screenWidth = 640;
    private static int screenHeight = 480;
    private static float speed = 1.0f;
    private static int x;
    private static int y;
    private static int wheelPosition;
    private static float fractionX;
    private static float fractionY;
    private static float fractionWheel;
    private static int buttons;
    private static int wheel;
    private static long pendingX;
    private static long pendingY;
    private static int pendingWheel;
    private static Point? lastAbsolute;
    private static int lastClickX = -777;
    private static int lastClickY = -777;
    private static uint doubleClickTime;

    public static float Speed
    {
        get => speed;
        set => speed = value;
    }

    private static float MoveScale => screenWidth * 0.00125f * speed;

    internal static void Attach(GameWindow gameWindow)
    {
        window = gameWindow;
        doubleClickTime = User32.GetDoubleClickTime();
        RawInputDevice device = new() { UsagePage = 1, Usage = 2, Flags = 0, Target = gameWindow.Handle };
        if (User32.RegisterRawInputDevices(&device, 1, (uint)sizeof(RawInputDevice)) == 0)
        {
            Log.Error("The mouse's raw input could not be registered");
        }
    }

    public static void SetArea(bool areaActive, int width, int height, bool isFullscreen)
    {
        screenWidth = width;
        screenHeight = height;
        if (window == null)
        {
            return;
        }
        if (!areaActive)
        {
            SetActive(false);
            taken = false;
            return;
        }
        if (isFullscreen || User32.GetForegroundWindow() == window.Handle)
        {
            fullscreen = isFullscreen;
            SetActive(true);
            taken = true;
        }
    }

    public static MouseState Update()
    {
        if (!active)
        {
            wheel = 0;
            return new MouseState(x, y, 0, buttons);
        }
        if (window != null && User32.GetForegroundWindow() == window.Handle)
        {
            Confine();
        }

        int startX = x;
        int startY = y;
        int startWheel = wheelPosition;
        foreach ((int button, bool pressed, uint time) in PendingButtons)
        {
            if (pressed == ((buttons & (1 << button)) != 0))
            {
                continue;
            }
            buttons = pressed ? buttons | (1 << button) : buttons & ~(1 << button);
            Events.Enqueue(new MouseEvent(false, button, pressed, pressed && IsDoubleClick(button, time)));
        }
        PendingButtons.Clear();

        Axis(ref x, ref fractionX, pendingX, MoveScale);
        Axis(ref y, ref fractionY, pendingY, MoveScale);
        Axis(ref wheelPosition, ref fractionWheel, pendingWheel, 1.0f / RawUnitsPerNotch);
        pendingX = 0;
        pendingY = 0;
        pendingWheel = 0;

        int movedX = x - startX;
        int movedY = y - startY;
        if (movedX != 0 || movedY != 0)
        {
            if (Clip(movedX, movedY))
            {
                SetActive(false);
            }
            Events.Enqueue(new MouseEvent(true, 0, false, false));
        }

        wheel = wheelPosition - startWheel;
        for (int notch = Math.Abs(wheel); notch > 0; notch--)
        {
            Events.Enqueue(new MouseEvent(false, WheelButton, wheel < 0, false));
        }
        return new MouseState(x, y, wheel, buttons);
    }

    public static bool NextEvent(out MouseEvent mouseEvent) => Events.TryDequeue(out mouseEvent);

    public static void Inject(int countsX, int countsY, int buttonsDown, int buttonsUp, int notches)
    {
        if (!active)
        {
            return;
        }
        pendingX += countsX;
        pendingY += countsY;
        pendingWheel += notches * RawUnitsPerNotch;
        uint time = (uint)Environment.TickCount;
        for (int button = 0; button < ButtonCount; button++)
        {
            if ((buttonsDown & (1 << button)) != 0)
            {
                PendingButtons.Add((button, true, time));
            }
        }
        for (int button = 0; button < ButtonCount; button++)
        {
            if ((buttonsUp & (1 << button)) != 0)
            {
                PendingButtons.Add((button, false, time));
            }
        }
    }

    internal static void OnFocus(bool focused)
    {
        if (window == null)
        {
            return;
        }
        SetActive(focused);
        taken = focused;
    }

    internal static void OnSystemMove()
    {
        if (window != null && taken && !active)
        {
            SetActive(true);
        }
    }

    internal static void OnRawInput(nint handle)
    {
        if (window == null)
        {
            return;
        }
        RawMouseInput input;
        uint size = (uint)sizeof(RawMouseInput);
        if (User32.GetRawInputData(handle, RawInputCommand, &input, &size, (uint)sizeof(RawInputHeader)) == unchecked((uint)-1) ||
            input.Header.Type != 0 || !active)
        {
            return;
        }

        RawMouse mouse = input.Mouse;
        if ((mouse.Flags & MoveAbsolute) != 0)
        {
            bool desktop = (mouse.Flags & VirtualDesktop) != 0;
            int left = desktop ? User32.GetSystemMetrics(User32.MetricVirtualScreenLeft) : 0;
            int top = desktop ? User32.GetSystemMetrics(User32.MetricVirtualScreenTop) : 0;
            int width = User32.GetSystemMetrics(desktop ? User32.MetricVirtualScreenWidth : User32.MetricScreenWidth);
            int height = User32.GetSystemMetrics(desktop ? User32.MetricVirtualScreenHeight : User32.MetricScreenHeight);
            Point point = new() { X = left + (int)((long)mouse.LastX * width / 65535), Y = top + (int)((long)mouse.LastY * height / 65535) };
            if (lastAbsolute is Point last)
            {
                pendingX += point.X - last.X;
                pendingY += point.Y - last.Y;
            }
            lastAbsolute = point;
        }
        else
        {
            pendingX += mouse.LastX;
            pendingY += mouse.LastY;
        }

        uint time = (uint)User32.GetMessageTime();
        for (int button = 0; button < ButtonCount; button++)
        {
            int downFlag = 1 << (button * 2);
            if ((mouse.ButtonFlags & downFlag) != 0)
            {
                PendingButtons.Add((button, true, time));
            }
            if ((mouse.ButtonFlags & (downFlag << 1)) != 0)
            {
                PendingButtons.Add((button, false, time));
            }
        }
        if ((mouse.ButtonFlags & WheelFlag) != 0)
        {
            pendingWheel += mouse.ButtonData;
        }
    }

    private static void SetActive(bool on)
    {
        PendingButtons.Clear();
        pendingX = 0;
        pendingY = 0;
        pendingWheel = 0;
        lastAbsolute = null;
        if (on)
        {
            if (active)
            {
                return;
            }
            active = true;
            fractionX = 0;
            fractionY = 0;
            if (window != null && !fullscreen && screenWidth > 0 && screenHeight > 0)
            {
                Point point;
                if (User32.GetCursorPos(&point) != 0 && User32.ScreenToClient(window.Handle, &point) != 0)
                {
                    (x, y) = WindowToGame(point);
                    wheelPosition = 0;
                }
            }
            x = Math.Clamp(x, 0, Math.Max(screenWidth - 1, 0));
            y = Math.Clamp(y, 0, Math.Max(screenHeight - 1, 0));
            Cursor.Show(false);
            cursorHidden = true;
            Confine();
            return;
        }

        active = false;
        Events.Clear();
        if (cursorHidden && window != null)
        {
            User32.ClipCursor(null);
            Point point = GameToWindow(x, y);
            if (User32.ClientToScreen(window.Handle, &point) != 0)
            {
                User32.SetCursorPos(point.X, point.Y);
            }
            Cursor.Show(true);
            cursorHidden = false;
        }
    }

    private static void Confine()
    {
        if (window == null)
        {
            return;
        }
        Rectangle area = window.RenderRectangle;
        Point topLeft = new() { X = area.Left, Y = area.Top };
        Point bottomRight = new() { X = area.Right, Y = area.Bottom };
        User32.ClientToScreen(window.Handle, &topLeft);
        User32.ClientToScreen(window.Handle, &bottomRight);
        Rect clip = new() { Left = topLeft.X, Top = topLeft.Y, Right = bottomRight.X, Bottom = bottomRight.Y };
        User32.ClipCursor(&clip);
    }

    private static (int X, int Y) WindowToGame(Point point)
    {
        Rectangle area = window!.RenderRectangle;
        if (area.Width <= 0 || area.Height <= 0)
        {
            return (point.X, point.Y);
        }
        return ((int)Math.Floor((point.X - area.Left) * (double)screenWidth / area.Width),
            (int)Math.Floor((point.Y - area.Top) * (double)screenHeight / area.Height));
    }

    private static Point GameToWindow(int gameX, int gameY)
    {
        Rectangle area = window!.RenderRectangle;
        if (screenWidth <= 0 || screenHeight <= 0)
        {
            return new Point { X = gameX, Y = gameY };
        }
        return new Point
        {
            X = area.Left + (int)Math.Floor(gameX * (double)area.Width / screenWidth),
            Y = area.Top + (int)Math.Floor(gameY * (double)area.Height / screenHeight),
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
        bool leaves = !fullscreen;
        bool left = false;
        if (movedX != 0)
        {
            if (x < 0)
            {
                if (leaves)
                {
                    left = true;
                }
                else
                {
                    x = 0;
                }
            }
            else if (x >= screenWidth)
            {
                if (leaves)
                {
                    left = true;
                }
                else
                {
                    x = screenWidth - 1;
                }
            }
        }
        if (movedY != 0)
        {
            if (y < 0)
            {
                if (leaves)
                {
                    return true;
                }
                y = 0;
            }
            else if (y >= screenHeight)
            {
                if (leaves)
                {
                    return true;
                }
                y = screenHeight - 1;
            }
        }
        return left;
    }

    private static bool IsDoubleClick(int button, uint time)
    {
        uint elapsed = time > PressTimes[button] ? time - PressTimes[button] : 0;
        int distanceX = x - lastClickX;
        int distanceY = y - lastClickY;
        lastClickX = x;
        lastClickY = y;
        bool doubleClick = elapsed < doubleClickTime && Math.Abs(distanceX) <= DoubleClickDistance &&
            Math.Abs(distanceY) <= DoubleClickDistance;
        PressTimes[button] = doubleClick ? time - doubleClickTime : time;
        return doubleClick;
    }
}
