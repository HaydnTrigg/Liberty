
namespace Liberty.Client;
using static Liberty.Client.SupportHandler_cpp;

public static partial class Globals
{
    public static void SupportHandler_Init()
    {
        active = false;
        current = null;
        suspended = 0;
    }

    public static void SupportHandler_ResetHotspot()
    {
        current = null;
    }

    public static void SupportHandler_ReleaseHotspot(Hotspot? hotspot)
    {
        if (hotspot == current)
        {
            current = null;
        }
    }

    public static bool SupportHandler_MouseMove(global::Liberty.Platform.Interop.Point? point)
    {
        if (suspended != 0)
        {
            return false;
        }
        Track(point);
        return current != null;
    }

    public static void SupportHandler_MouseLeave()
    {
        active = false;
        if (current != null)
        {
            global::Liberty.Platform.Interop.Point point = default;
            current.hot = false;
            current.notify(Hotspot.MOUSE_LEAVE, point);
        }
        current = null;
    }

    public static bool SupportHandler_MouseButton(uint message, global::Liberty.Platform.Interop.Point? point)
    {
        if (suspended != 0)
        {
            return false;
        }
        Track(point);
        if (current == null)
        {
            return false;
        }
        if (message == WM_LBUTTONDOWN)
        {
            current.notify(Hotspot.MOUSE_CLICK, point);
        }
        return true;
    }

    public static void SupportHandler_Update(float dt)
    {
        if (active)
        {
            SupportHandler_MouseMove(lastPoint);
        }
    }

    public static void SupportHandler_Set()
    {
        suspended = 1;
    }

    public static void SupportHandler_Clear()
    {
        suspended = 0;
    }

    public static bool SupportHandler_KeyDown(uint window, long wparam, long lparam)
    {
        return false;
    }

    public static bool SupportHandler_KeyUp(uint window, long wparam, long lparam)
    {
        return false;
    }

    public static bool SupportHandler_Unknown04(uint window, uint message, uint wparam)
    {
        return false;
    }
}

internal static partial class SupportHandler_cpp
{
    internal static int suspended = 0;
    internal static Hotspot? current;
    internal static bool active = false;
    internal static global::Liberty.Platform.Interop.Point lastPoint;

    internal static void Track(global::Liberty.Platform.Interop.Point? point)
    {
        active = true;
        lastPoint = point!.Value;
        Hotspot? found = null;
        Hotspot.find(point, ref found);
        if (found == current)
        {
            return;
        }

        if (current != null)
        {
            current.hot = false;
            current.notify(Hotspot.MOUSE_LEAVE, point);
        }
        current = found;
        if (current != null)
        {
            current.hot = true;
            current.notify(Hotspot.MOUSE_ENTER, point);
        }
    }

    public partial class LocalHandler : Event.Handler
    {
        public LocalHandler()
        {
            ((Event.Handler)this).add(USER_MOVE);
            ((Event.Handler)this).add(USER_BUTTON0);
        }

        public virtual bool handle(int @event)
        {
            global::Liberty.Platform.Interop.Point point = MousePosition;
            switch (@event)
            {
                case USER_MOVE:
                    {
                        bool result = SupportHandler_MouseMove(point);
                        if (!result)
                        {
                            SupportHandler_MouseLeave();
                        }
                        return result;
                    }

                case USER_BUTTON0:
                    if (KeyMap_GetState()!.down)
                    {
                        return SupportHandler_MouseButton(WM_LBUTTONDOWN, point);
                    }
                    break;
            }
            return false;
        }
    }

    internal static LocalHandler handler;
}
