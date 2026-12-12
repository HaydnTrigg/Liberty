using System.Collections.Generic;

namespace Liberty.Client.Bases;

public class Hotspot
{
    public const int MouseEnter = 1;
    public const int MouseLeave = 2;
    public const int MouseClick = 3;

    public ScreenRectangle GetRect()
    {
        return Rect;
    }

    public SupportObject? Owner;
    public bool Enabled;
    public ScreenRectangle Rect = new();
    public SupportObject? Target;

    public Hotspot()
    {
        Owner = null;
        Enabled = false;
        Rect.Initialize(0, 0, 0, 0);
        All().Add(this);
    }

    protected virtual void Destruct()
    {
        HotspotMouse.ReleaseHotspot(this);
        All().Remove(this);
    }

    public void Delete() => Destruct();

    public void Notify(int @event)
    {
        if (Owner == null)
        {
            return;
        }

        switch (@event)
        {
            case MouseEnter:
                Owner.OnHotspotEnter();
                break;
            case MouseLeave:
                Owner.OnHotspotLeave();
                break;
            case MouseClick:
                Owner.OnHotspotClick();
                break;
        }
    }

    public void UpdateRect(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Vector position = EngineHost.Engine.GetPosition(Target!.GetInstance());
        float x = 0, y = 0, radius = 0;
        if (ScreenProjection.GetBoundingCircle(camera, position, 1.0f, ref x, ref y, ref radius))
        {
            int left = DoubleToInt(global::System.Math.Floor(x - radius * (1.2f * 0.5) + 0.5));
            int top = DoubleToInt(global::System.Math.Floor(y - radius + 0.5));
            int width = DoubleToInt(global::System.Math.Floor(radius * 1.2f + 0.5));
            int height = DoubleToInt(global::System.Math.Floor(radius * 2 + 0.5));
            Rect = new ScreenRectangle(left, top, width, height);
        }
        else
        {
            Rect = new ScreenRectangle();
        }
    }

    public static void Find(global::Liberty.Platform.Interop.Point? point, ref Hotspot? found)
    {
        Hotspot? best = null;
        float bestDistance = 0.0f;
        foreach (var hotspot in All())
        {
            if (!hotspot!.Enabled || !hotspot.Rect.PointIsInside(point!.Value.X, point.Value.Y))
            {
                continue;
            }

            hotspot.Rect.GetCenter(out int centerX, out int centerY);
            float distance = 1.0f;
            int width = hotspot.Rect.GetWidth();
            int height = hotspot.Rect.GetHeight();
            if (width > 0 && height > 0)
            {
                float offsetX = (float)(point.Value.X - centerX) / width;
                float offsetY = (float)(point.Value.Y - centerY) / height;
                distance = offsetX * offsetX + offsetY * offsetY;
            }
            if (best == null || distance < bestDistance)
            {
                bestDistance = distance;
                best = hotspot;
            }
        }

        found = best;
    }

    public static void ReportLeaks()
    {
        foreach (var hotspot in All())
        {
            GameLog.Warning($"hotspot = {hotspot} id = -1 not freed");
        }
    }

    internal static List<Hotspot?>? s_all;

    internal static List<Hotspot?> All()
    {
        s_all ??= new List<Hotspot?>();
        return s_all;
    }
}
