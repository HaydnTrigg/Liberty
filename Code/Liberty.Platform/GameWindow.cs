using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public delegate int WindowMessageHandler(nint window, uint message, long wParam, long lParam, ref long result);

public delegate int KeyMessageHandler(nint window, uint message, long wParam, long lParam);

public sealed class WindowHandlers(WindowMessageHandler? message, KeyMessageHandler? keyMessage, Action? beforePump)
{
    public WindowMessageHandler? Message { get; } = message;

    public KeyMessageHandler? KeyMessage { get; } = keyMessage;

    public Action? BeforePump { get; } = beforePump;
}

public sealed unsafe class GameWindow
{
    public const string Name = "Liberty";

    private const uint WindowStyle = User32.StyleCaption | User32.StyleSystemMenu | User32.StyleMinimizeBox | User32.StyleClipChildren;

    private static WindowHandlers? handlers;

    private bool applicationActive = true;

    private GameWindow(nint handle)
    {
        Handle = handle;
    }

    public static GameWindow? Main { get; private set; }

    public event Action<int>? KeyDown;

    public event Action<bool>? ActiveChanged;

    public nint Handle { get; }

    public bool IsFullscreen { get; private set; }

    public int RenderWidth { get; private set; }

    public int RenderHeight { get; private set; }

    public int ClientWidth => ClientRectangle().Right;

    public int ClientHeight => ClientRectangle().Bottom;

    public Rectangle RenderRectangle
    {
        get
        {
            Rect client = ClientRectangle();
            if (RenderWidth <= 0 || RenderHeight <= 0 || client.Right <= 0 || client.Bottom <= 0)
            {
                return new Rectangle(0, 0, client.Right, client.Bottom);
            }
            double scale = Math.Min((double)client.Right / RenderWidth, (double)client.Bottom / RenderHeight);
            int width = (int)Math.Round(RenderWidth * scale);
            int height = (int)Math.Round(RenderHeight * scale);
            return new Rectangle((client.Right - width) / 2, (client.Bottom - height) / 2, width, height);
        }
    }

    public static GameWindow Create(nint icon, bool fullscreen, int width, int height, WindowHandlers windowHandlers)
    {
        if (Main != null)
        {
            throw new InvalidOperationException("The game window exists already.");
        }
        handlers = windowHandlers;

        nint instance = Kernel32.GetModuleHandleW(null);
        fixed (char* className = Name)
        {
            WindowClass windowClass = new()
            {
                Size = (uint)sizeof(WindowClass),
                Style = User32.ClassDoubleClicks,
                Procedure = &WindowProcedure,
                Instance = instance,
                Icon = icon,
                Cursor = User32.LoadCursorW(0, User32.IdcArrow),
                Background = Gdi32.GetStockObject(Gdi32.BlackBrush),
                ClassName = className,
            };
            User32.RegisterClassExW(&windowClass);

            width = width != 0 ? width : 640;
            height = height != 0 ? height : 480;
            int x = 0;
            int y = 0;
            if (!fullscreen)
            {
                x = y = User32.UseDefault;
                Rect frame = new() { Right = width, Bottom = height };
                if (User32.AdjustWindowRectExForDpi(&frame, WindowStyle, 0, 0, User32.GetDpiForSystem()) != 0)
                {
                    width = frame.Right - frame.Left;
                }
                height = frame.Bottom - frame.Top;
            }

            nint handle = User32.CreateWindowExW(0, className, className, WindowStyle, x, y, width, height, 0, 0, instance, null);
            if (handle == 0)
            {
                throw new InvalidOperationException($"The game window could not be made ({Marshal.GetLastPInvokeError()}).");
            }
            Main = new GameWindow(handle);
            Input.Mouse.Attach(Main);
            Ime.Enable(false);
            return Main;
        }
    }

    public void SetMode(bool fullscreen, int width, int height, bool hidden)
    {
        RenderWidth = width;
        RenderHeight = height;
        IsFullscreen = fullscreen;

        if (fullscreen)
        {
            MonitorInfo monitor = new() { Size = (uint)sizeof(MonitorInfo) };
            User32.GetMonitorInfoW(User32.MonitorFromWindow(Handle, User32.MonitorDefaultToNearest), &monitor);
            int monitorWidth = monitor.Monitor.Right - monitor.Monitor.Left;
            int monitorHeight = monitor.Monitor.Bottom - monitor.Monitor.Top;

            User32.SetWindowLongW(Handle, User32.StyleIndex, unchecked((int)User32.StylePopup));
            User32.SetWindowPos(Handle, 0, 0, 0, 0, 0, User32.SwpNoSize | User32.SwpNoMove | User32.SwpNoZOrder | User32.SwpFrameChanged);
            User32.SetWindowPos(Handle, applicationActive ? User32.Topmost : User32.NotTopmost, monitor.Monitor.Left, monitor.Monitor.Top,
                Math.Max(width, monitorWidth), Math.Max(height, monitorHeight), User32.SwpNoCopyBits);
            User32.ShowWindow(Handle, User32.ShowNormal);
            return;
        }

        User32.SetWindowLongW(Handle, User32.StyleIndex, unchecked((int)WindowStyle));
        User32.SetWindowPos(Handle, 0, 0, 0, 0, 0, User32.SwpNoSize | User32.SwpNoMove | User32.SwpNoZOrder | User32.SwpFrameChanged);
        Rect frame = new() { Right = width, Bottom = height };
        User32.AdjustWindowRectExForDpi(&frame, (uint)User32.GetWindowLongW(Handle, User32.StyleIndex), User32.GetMenu(Handle) != 0 ? 1 : 0,
            (uint)User32.GetWindowLongW(Handle, User32.ExtendedStyleIndex), User32.GetDpiForWindow(Handle));
        User32.SetWindowPos(Handle, User32.NotTopmost, 0, 0, frame.Right - frame.Left, frame.Bottom - frame.Top,
            User32.SwpNoMove | User32.SwpNoCopyBits);
        User32.ShowWindow(Handle, hidden ? User32.ShowHide : User32.ShowNormal);
        User32.InvalidateRect(0, null, 1);
    }

    internal static bool FilterMessage(in Message message)
    {
        if (message.Id is User32.WmKeyDown or User32.WmSysKeyDown)
        {
            Main?.KeyDown?.Invoke((int)message.WParam);
        }
        return handlers?.KeyMessage != null && handlers.KeyMessage(message.Window, message.Id, (long)message.WParam, message.LParam) != 0;
    }

    internal static void BeforePump() => handlers?.BeforePump?.Invoke();

    private Rect ClientRectangle()
    {
        Rect client;
        User32.GetClientRect(Handle, &client);
        return client;
    }

    private void OnActivateApplication(bool active)
    {
        applicationActive = active;
        if (IsFullscreen)
        {
            User32.SetWindowPos(Handle, active ? User32.Topmost : User32.NotTopmost, 0, 0, 0, 0,
                User32.SwpNoMove | User32.SwpNoSize | User32.SwpNoActivate);
        }
        ActiveChanged?.Invoke(active);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WindowProcedure(nint window, uint message, nuint wParam, nint lParam)
    {
        try
        {
            if (message == User32.WmActivateApp && Main != null && Main.Handle == window)
            {
                Main.OnActivateApplication(wParam != 0);
            }

            long handled = 0;
            if (handlers?.Message != null && handlers.Message(window, message, (long)wParam, lParam, ref handled) != 0)
            {
                return (nint)handled;
            }

            switch (message)
            {
                case User32.WmInput:
                    Input.Mouse.OnRawInput(lParam);
                    break;
                case User32.WmSetFocus:
                    Input.Mouse.OnFocus(true);
                    break;
                case User32.WmKillFocus:
                    Input.Mouse.OnFocus(false);
                    break;
                case User32.WmMouseMove:
                    Input.Mouse.OnSystemMove();
                    break;
                case User32.WmClose:
                    User32.DestroyWindow(window);
                    return 0;
                case User32.WmDestroy:
                    User32.PostQuitMessage(0);
                    return 0;
            }
            return User32.DefWindowProcW(window, message, wParam, lParam);
        }
        catch (Exception exception)
        {
            Log.Fatal($"The game window's procedure failed: {exception}");
            Environment.FailFast("The game window's procedure failed.", exception);
            return 0;
        }
    }
}
