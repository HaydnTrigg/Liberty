using System;
using System.Collections.Generic;
using Liberty.Engine.Cameras;
using Liberty.Platform.Interop;

namespace Liberty.Client.Bases;

public class Hotspot
{
    public SupportObject? Owner;
    public bool Enabled;
    public ScreenRectangle Rect = new();
    public required SupportObject Target;

    public Hotspot()
    {
        Rect.Initialize(0, 0, 0, 0);
        All().Add(this);
    }

    public virtual void Delete()
    {
        HotspotMouse.ReleaseHotspot(this);
        All().Remove(this);
    }

    public void Notify(HotspotMouseEvent @event)
    {
        if (Owner == null)
        {
            return;
        }

        switch (@event)
        {
            case HotspotMouseEvent.Enter:
                Owner.OnHotspotEnter();
                break;
            case HotspotMouseEvent.Leave:
                Owner.OnHotspotLeave();
                break;
            case HotspotMouseEvent.Click:
                Owner.OnHotspotClick();
                break;
        }
    }

    public void UpdateRect(IRenderCamera camera)
    {
        Vector position = Target.GetInstance()?.Position ?? default;
        float x = 0, y = 0, radius = 0;
        if (ScreenProjection.GetBoundingCircle(camera, position, 1.0f, ref x, ref y, ref radius))
        {
            int left = DoubleToInt(Math.Floor(x - radius * (1.2f * 0.5) + 0.5));
            int top = DoubleToInt(Math.Floor(y - radius + 0.5));
            int width = DoubleToInt(Math.Floor(radius * 1.2f + 0.5));
            int height = DoubleToInt(Math.Floor(radius * 2 + 0.5));
            Rect = new ScreenRectangle(left, top, width, height);
        }
        else
        {
            Rect = new ScreenRectangle();
        }
    }

    public static void Find(Point point, ref Hotspot? found)
    {
        Hotspot? best = null;
        float bestDistance = 0.0f;
        foreach (var hotspot in All())
        {
            if (!hotspot.Enabled || !hotspot.Rect.PointIsInside(point.X, point.Y))
            {
                continue;
            }

            hotspot.Rect.GetCenter(out int centerX, out int centerY);
            float distance = 1.0f;
            int width = hotspot.Rect.GetWidth();
            int height = hotspot.Rect.GetHeight();
            if (width > 0 && height > 0)
            {
                float offsetX = (float)(point.X - centerX) / width;
                float offsetY = (float)(point.Y - centerY) / height;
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
            Log.Warning($"hotspot = {hotspot} id = -1 not freed");
        }
    }

    internal static List<Hotspot>? s_all;

    internal static List<Hotspot> All()
    {
        s_all ??= new List<Hotspot>();
        return s_all;
    }
}
