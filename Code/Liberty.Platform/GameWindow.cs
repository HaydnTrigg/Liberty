using System;
using System.Drawing;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public sealed class GameWindow
{
    public const string Name = "Liberty";

    public const int DefaultWidth = 640;

    public const int DefaultHeight = 480;

    private const uint WindowStyle = User32.StyleCaption | User32.StyleSystemMenu | User32.StyleMinimizeBox | User32.StyleClipChildren;

    private static WindowHandlers? s_handlers;

    private bool _applicationActive = true;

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
        s_handlers = windowHandlers;

        nint instance = Kernel32.GetModuleHandleW(null);
        User32.RegisterWindowClass(Name, User32.ClassDoubleClicks, instance, icon, User32.LoadCursorW(0, User32.IdcArrow),
            Gdi32.GetStockObject(Gdi32.BlackBrush), WindowProcedure);

        width = width != 0 ? width : DefaultWidth;
        height = height != 0 ? height : DefaultHeight;
        int x = 0;
        int y = 0;
        if (!fullscreen)
        {
            x = y = User32.UseDefault;
            Rect frameAroundClientArea = new() { Right = width, Bottom = height };
            if (User32.AdjustWindowRectExForDpi(ref frameAroundClientArea, WindowStyle, false, 0, User32.GetDpiForSystem()))
            {
                width = frameAroundClientArea.Right - frameAroundClientArea.Left;
            }
            height = frameAroundClientArea.Bottom - frameAroundClientArea.Top;
        }

        nint handle = User32.CreateWindowExW(0, Name, Name, WindowStyle, x, y, width, height, 0, 0, instance, 0);
        if (handle == 0)
        {
            throw new InvalidOperationException($"The game window could not be made ({Marshal.GetLastPInvokeError()}).");
        }
        Main = new GameWindow(handle);
        Input.Mouse.Attach(Main);
        Ime.Enable(false);
        return Main;
    }

    public void SetMode(bool fullscreen, int width, int height, bool hidden)
    {
        RenderWidth = width;
        RenderHeight = height;
        IsFullscreen = fullscreen;

        if (fullscreen)
        {
            MonitorInfo monitor = new() { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            User32.GetMonitorInfoW(User32.MonitorFromWindow(Handle, User32.MonitorDefaultToNearest), ref monitor);
            int monitorWidth = monitor.Monitor.Right - monitor.Monitor.Left;
            int monitorHeight = monitor.Monitor.Bottom - monitor.Monitor.Top;

            User32.SetWindowLongW(Handle, User32.StyleIndex, unchecked((int)User32.StylePopup));
            User32.SetWindowPos(Handle, 0, 0, 0, 0, 0, User32.SwpNoSize | User32.SwpNoMove | User32.SwpNoZOrder | User32.SwpFrameChanged);
            User32.SetWindowPos(Handle, _applicationActive ? User32.Topmost : User32.NotTopmost, monitor.Monitor.Left, monitor.Monitor.Top,
                Math.Max(width, monitorWidth), Math.Max(height, monitorHeight), User32.SwpNoCopyBits);
            User32.ShowWindow(Handle, User32.ShowNormal);
            return;
        }

        User32.SetWindowLongW(Handle, User32.StyleIndex, unchecked((int)WindowStyle));
        User32.SetWindowPos(Handle, 0, 0, 0, 0, 0, User32.SwpNoSize | User32.SwpNoMove | User32.SwpNoZOrder | User32.SwpFrameChanged);
        Rect frame = new() { Right = width, Bottom = height };
        User32.AdjustWindowRectExForDpi(ref frame, (uint)User32.GetWindowLongW(Handle, User32.StyleIndex), User32.GetMenu(Handle) != 0,
            (uint)User32.GetWindowLongW(Handle, User32.ExtendedStyleIndex), User32.GetDpiForWindow(Handle));
        User32.SetWindowPos(Handle, User32.NotTopmost, 0, 0, frame.Right - frame.Left, frame.Bottom - frame.Top,
            User32.SwpNoMove | User32.SwpNoCopyBits);
        User32.ShowWindow(Handle, hidden ? User32.ShowHide : User32.ShowNormal);
        User32.InvalidateRect(0, 0, true);
    }

    internal static bool FilterMessage(in Message message)
    {
        if (message.Id is User32.WmKeyDown or User32.WmSysKeyDown)
        {
            Main?.KeyDown?.Invoke((int)message.WParam);
        }
        return s_handlers?.KeyMessage != null && s_handlers.KeyMessage(message.Window, message.Id, (long)message.WParam, message.LParam);
    }

    internal static void BeforePump() => s_handlers?.BeforePump?.Invoke();

    private Rect ClientRectangle()
    {
        User32.GetClientRect(Handle, out Rect client);
        return client;
    }

    private void OnActivateApplication(bool active)
    {
        _applicationActive = active;
        if (IsFullscreen)
        {
            User32.SetWindowPos(Handle, active ? User32.Topmost : User32.NotTopmost, 0, 0, 0, 0,
                User32.SwpNoMove | User32.SwpNoSize | User32.SwpNoActivate);
        }
        ActiveChanged?.Invoke(active);
    }

    private static nint WindowProcedure(nint window, uint message, nuint wParam, nint lParam)
    {
        try
        {
            if (message == User32.WmActivateApp && Main != null && Main.Handle == window)
            {
                Main.OnActivateApplication(wParam != 0);
            }

            long handled = 0;
            if (s_handlers?.Message != null && s_handlers.Message(window, message, (long)wParam, lParam, ref handled))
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
