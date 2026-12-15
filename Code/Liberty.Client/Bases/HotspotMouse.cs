using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public static class HotspotMouse
{
    public static void Initialize()
    {
        s_tracking = false;
        s_current = null;
        s_suspended = false;
    }

    public static bool MouseButton(uint message, global::Liberty.Platform.Interop.Point point)
    {
        if (s_suspended)
        {
            return false;
        }
        Track(point);
        if (s_current == null)
        {
            return false;
        }
        if (message == WindowMessages.LeftButtonDown)
        {
            s_current.Notify(HotspotMouseEvent.Click);
        }
        return true;
    }

    public static void MouseLeave()
    {
        s_tracking = false;
        if (s_current != null)
        {
            s_current.Notify(HotspotMouseEvent.Leave);
        }
        s_current = null;
    }

    public static bool MouseMove(global::Liberty.Platform.Interop.Point point)
    {
        if (s_suspended)
        {
            return false;
        }
        Track(point);
        return s_current != null;
    }

    public static void ReleaseHotspot(Hotspot? hotspot)
    {
        if (hotspot == s_current)
        {
            s_current = null;
        }
    }

    public static void ResetHotspot()
    {
        s_current = null;
    }

    public static void Update()
    {
        if (s_tracking)
        {
            MouseMove(s_lastPoint);
        }
    }

    public static void Suspend()
    {
        s_suspended = true;
    }

    public static void Resume()
    {
        s_suspended = false;
    }

    internal static bool s_suspended = false;
    internal static Hotspot? s_current;
    internal static bool s_tracking = false;
    internal static global::Liberty.Platform.Interop.Point s_lastPoint;

    internal static void Track(global::Liberty.Platform.Interop.Point point)
    {
        s_tracking = true;
        s_lastPoint = point;
        Hotspot? found = null;
        Hotspot.Find(point, ref found);
        if (found == s_current)
        {
            return;
        }

        if (s_current != null)
        {
            s_current.Notify(HotspotMouseEvent.Leave);
        }
        s_current = found;
        if (s_current != null)
        {
            s_current.Notify(HotspotMouseEvent.Enter);
        }
    }

    public class LocalHandler : Event.IHandler
    {
        public LocalHandler()
        {
            ((Event.IHandler)this).Add(UserCommand.Move);
            ((Event.IHandler)this).Add(UserCommand.Button0);
        }

        public virtual bool Handle(UserCommand @event)
        {
            global::Liberty.Platform.Interop.Point point = Mouse.Position;
            switch (@event)
            {
                case UserCommand.Move:
                    {
                        bool result = MouseMove(point);
                        if (!result)
                        {
                            MouseLeave();
                        }
                        return result;
                    }

                case UserCommand.Button0:
                    if (KeyMap.GetState().Down)
                    {
                        return MouseButton(WindowMessages.LeftButtonDown, point);
                    }
                    break;
            }
            return false;
        }
    }
}
