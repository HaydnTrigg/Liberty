using System;
using Liberty.Engine.Cameras;

namespace Liberty.Game.Common;

public static class ScreenProjection
{
    public static bool GetBoundingCircle(IRenderCamera camera, in Vector center, float radius, ref float x, ref float y, ref float screenRadius)
    {
        Vector view = new Transform(camera.Orientation, camera.Position).InverseRotateTranslate(center);
        if (view.Z > -camera.ZNear)
        {
            return false;
        }

        ViewPane pane = camera.Pane;
        float centerX = (pane.Right - pane.Left) * 0.5f + pane.Left;
        float centerY = (pane.Bottom - pane.Top) * 0.5f + pane.Top;
        float inverseDepth = (float)(-1.0 / view.Z);
        float projectedX = view.X * inverseDepth;

        x = camera.HorizontalProjectionConstant * camera.ZNear * projectedX + centerX;
        y = camera.VerticalProjectionConstant * camera.ZNear * (view.Y * inverseDepth) + centerY;

        float distance = MathF.Sqrt(view.Y * view.Y + (view.X * view.X + view.Z * view.Z));
        if (radius > distance)
        {
            radius = distance;
        }

        float offsetX = MathF.Abs(x - centerX);
        float offsetY = MathF.Abs(y - centerY);
        projectedX = MathF.Abs(projectedX);
        float angle = MathF.Atan(projectedX);
        float spread = MathF.Asin(radius / distance);
        float edge = projectedX - MathF.Tan(angle - spread);

        screenRadius = camera.HorizontalProjectionConstant * edge * camera.ZNear;
        return ((pane.Right - pane.Left + 1) >> 1) + screenRadius > offsetX && offsetY < ((pane.Bottom - pane.Top + 1) >> 1) + screenRadius;
    }

    public static bool GetBoundingRectangle(IRenderCamera camera, in Vector center, float radius, ref ViewPane bounds)
    {
        float x = 0;
        float y = 0;
        float screenRadius = 0;
        if (ScreenProjection.GetBoundingCircle(camera, center, radius, ref x, ref y, ref screenRadius))
        {
            bounds.Left = FloatToInt(x - screenRadius);
            bounds.Top = FloatToInt(y - screenRadius);
            bounds.Right = FloatToInt(x + screenRadius);
            bounds.Bottom = FloatToInt(y + screenRadius);
            return true;
        }
        return false;
    }
}
