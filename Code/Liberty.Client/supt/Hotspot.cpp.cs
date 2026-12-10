
namespace Liberty.Client;
using static Liberty.Client.Hotspot_cpp;

public partial class Hotspot
{
    public Hotspot()
    {
        owner = null;
        id = -1;
        enabled = false;
        hot = false;
        rect.init(0, 0, 0, 0);
        Hotspots().push_back(this);
    }

    protected virtual void Destruct()
    {
        SupportHandler_ReleaseHotspot(this);
        Hotspots().remove(this);
    }

    public void Delete() => Destruct();

    public void notify(int @event, global::Liberty.Platform.Interop.Point? point)
    {
        if (owner == null)
        {
            return;
        }

        switch (@event)
        {
            case MOUSE_ENTER:
                owner.on_hotspot_enter(id, point);
                break;
            case MOUSE_LEAVE:
                owner.on_hotspot_leave(id, point);
                break;
            case MOUSE_CLICK:
                owner.on_hotspot_click(id, point);
                break;
        }
    }

    public void update_rect(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Vector position = DALib.Engine.GetPosition(target!.get_instance());
        float x = 0, y = 0, radius = 0, depth = 0;
        if (get_projected_bounding_sphere(camera, position, 1.0f, ref x, ref y, ref radius, ref depth) != 0)
        {
            offscreen = false;
            int left = DoubleToInt(global::System.Math.Floor(x - radius * (1.2f * 0.5) + 0.5));
            int top = DoubleToInt(global::System.Math.Floor(y - radius + 0.5));
            int width = DoubleToInt(global::System.Math.Floor(radius * 1.2f + 0.5));
            int height = DoubleToInt(global::System.Math.Floor(radius * 2 + 0.5));
            rect = new Rect(left, top, width, height);
        }
        else
        {
            offscreen = true;
            rect = new Rect();
        }
    }

    public static bool find(global::Liberty.Platform.Interop.Point? point, ref Hotspot? found)
    {
        Hotspot? best = null;
        float best_distance = 0.0f;
        foreach (var hotspot in Hotspots())
        {
            if (!hotspot!.enabled || !hotspot.rect.point_is_inside(point!.Value.X, point.Value.Y))
            {
                continue;
            }

            int cx = 0, cy = 0;
            hotspot.rect.get_center(ref cx, ref cy);
            float distance = 1.0f;
            int width = hotspot.rect.width();
            int height = hotspot.rect.height();
            if (width > 0 && height > 0)
            {
                float dx = (float)(point.Value.X - cx) / width;
                float dy = (float)(point.Value.Y - cy) / height;
                distance = dx * dx + dy * dy;
            }
            if (best == null || distance < best_distance)
            {
                best_distance = distance;
                best = hotspot;
            }
        }

        found = best;
        return best != null;
    }

    public static bool report_leaks()
    {
        foreach (var hotspot in Hotspots())
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: hotspot = %p id = %d not freed\n", "Lancer/supt/Hotspot.cpp",
                133, hotspot, hotspot!.id);
        }
        return Hotspots().empty();
    }
}

internal static partial class Hotspot_cpp
{
    internal static StdList<Hotspot?>? Hotspots_hotspots;

    internal static StdList<Hotspot?> Hotspots()
    {
        Hotspots_hotspots ??= new StdList<Hotspot?>();
        return Hotspots_hotspots;
    }
}
