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

    public static int ShowCommand { get; set; } = StartupShowCommand();

    private static bool s_quit;

    private readonly WindowMessageHandler _message;

    private readonly Func<KeyInput, bool> _key;

    private readonly Action _beforePump;

    private bool _applicationActive = true;

    private bool _fullscreen;

    private GameWindow(nint handle, WindowMessageHandler message, Func<KeyInput, bool> key, Action beforePump)
    {
        Handle = handle;
        _message = message;
        _key = key;
        _beforePump = beforePump;
    }

    public static GameWindow? Main { get; private set; }

    public static int ExitCode { get; private set; }

    public event Action<VirtualKey>? KeyDown;

    public nint Handle { get; }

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

    public static GameWindow Create(nint icon, bool fullscreen, int width, int height, WindowMessageHandler message,
        Func<KeyInput, bool> key, Action beforePump)
    {
        if (Main != null)
        {
            throw new InvalidOperationException("The game window exists already.");
        }

        nint instance = Kernel32.GetModuleHandleW(null);
        User32.RegisterWindowClass(Name, User32.ClassDoubleClicks, instance, icon, User32.LoadCursorW(0, User32.IdcArrow),
            Gdi.GetStockObject(Gdi.BlackBrush), WindowProcedure);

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
        Main = new GameWindow(handle, message, key, beforePump);
        Input.Mouse.Attach(Main);
        Ime.Enable(false);
        return Main;
    }

    public void SetMode(bool fullscreen, int width, int height, bool hidden)
    {
        RenderWidth = width;
        RenderHeight = height;
        _fullscreen = fullscreen;

        if (fullscreen)
        {
            User32.MonitorInfo monitor = new() { Size = (uint)Marshal.SizeOf<User32.MonitorInfo>() };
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
        User32.SetWindowPos(Handle, 0, 0, 0, 0, 0, User32.SwpNoSize | User32.SwpNoMove | User32.SwpNoZOrder | User32.SwpFrameChanged | User32.SwpNoActivate);
        Rect frame = new() { Right = width, Bottom = height };
        User32.AdjustWindowRectExForDpi(ref frame, (uint)User32.GetWindowLongW(Handle, User32.StyleIndex), User32.GetMenu(Handle) != 0,
            (uint)User32.GetWindowLongW(Handle, User32.ExtendedStyleIndex), User32.GetDpiForWindow(Handle));
        User32.SetWindowPos(Handle, User32.NotTopmost, 0, 0, frame.Right - frame.Left, frame.Bottom - frame.Top,
            User32.SwpNoMove | User32.SwpNoCopyBits | User32.SwpNoActivate);
        User32.ShowWindow(Handle, hidden ? User32.ShowHide : ShowCommand);
        User32.InvalidateRect(0, 0, true);
    }

    public static bool Pump()
    {
        if (s_quit)
        {
            return false;
        }
        Main?._beforePump();
        while (User32.PeekMessageW(out User32.Message message, 0, 0, 0, User32.PeekNoRemove))
        {
            if (User32.GetMessageW(out message, 0, 0, 0) == 0)
            {
                s_quit = true;
                ExitCode = (int)message.WParam;
                return false;
            }
            if (Main?.FilterMessage(message) == true)
            {
                continue;
            }
            User32.TranslateMessage(message);
            User32.DispatchMessageW(message);
        }
        return true;
    }

    private bool FilterMessage(in User32.Message message)
    {
        VirtualKey key = (VirtualKey)message.WParam;
        switch (message.Id)
        {
            case WindowMessage.KeyDown:
            case WindowMessage.SystemKeyDown:
                Keyboard.Press(key, true);
                KeyDown?.Invoke(key);
                return _key(KeyInput.Pressed(key, (message.LParam & Keyboard.PreviousStateFlag) != 0));
            case WindowMessage.KeyUp:
            case WindowMessage.SystemKeyUp:
                Keyboard.Press(key, false);
                return _key(KeyInput.Released(key));
            case WindowMessage.Character:
                return _key(KeyInput.Typed((char)message.WParam));
            default:
                return false;
        }
    }

    private static int StartupShowCommand()
    {
        Kernel32.GetStartupInfoW(out Kernel32.StartupInfo startup);
        return (startup.Flags & Kernel32.StartUseShowWindow) != 0 ? startup.ShowWindow : User32.ShowNormal;
    }

    private Rect ClientRectangle()
    {
        User32.GetClientRect(Handle, out Rect client);
        return client;
    }

    private void OnActivateApplication(bool active)
    {
        _applicationActive = active;
        if (_fullscreen)
        {
            User32.SetWindowPos(Handle, active ? User32.Topmost : User32.NotTopmost, 0, 0, 0, 0,
                User32.SwpNoMove | User32.SwpNoSize | User32.SwpNoActivate);
        }
    }

    private static nint WindowProcedure(nint window, WindowMessage message, nuint wParam, nint lParam)
    {
        try
        {
            if (message == WindowMessage.ActivateApp && Main != null && Main.Handle == window)
            {
                Main.OnActivateApplication(wParam != 0);
            }

            if (Main != null && Main._message(message, wParam, lParam, out nint handled))
            {
                return handled;
            }

            switch (message)
            {
                case WindowMessage.ImeCharacter when Main != null:
                    Main._key(KeyInput.Typed((char)wParam));
                    return 0;
                case WindowMessage.Input:
                    Input.Mouse.OnRawInput(lParam);
                    break;
                case WindowMessage.SetFocus:
                    Input.Mouse.OnFocus(true);
                    break;
                case WindowMessage.KillFocus:
                    Input.Mouse.OnFocus(false);
                    Keyboard.ReleaseAll();
                    break;
                case WindowMessage.MouseMove:
                    Input.Mouse.OnSystemMove();
                    break;
                case WindowMessage.Close:
                    User32.DestroyWindow(window);
                    return 0;
                case WindowMessage.Destroy:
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
