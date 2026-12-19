using System;
using Liberty.Client.Common;
using Liberty.Platform.Interop;

namespace Liberty.Client.Interface;

public static class MouseRay
{
    public static Vector ScreenToWorld(EngineCamera camera, float pixelX, float pixelY)
    {
        Vector viewPoint = camera.ScreenToView(pixelX, pixelY);
        return camera.Transform.Orientation * viewPoint;
    }

    public static bool WorldToPixel(in Vector point, ref Point pixel)
    {
        Vector screen = default;
        if (!WindowManager.Camera.VectorToScreen(ref screen, point))
        {
            return false;
        }
        pixel.X = FloatToInt(MathF.Floor(screen.X + 0.5f));
        pixel.Y = FloatToInt(MathF.Floor(screen.Y + 0.5f));
        return true;
    }

    public static void Direction(ref Vector direction)
    {
        direction = ScreenToWorld(WindowManager.Camera, (float)Mouse.Position.X, (float)Mouse.Position.Y);
        direction.Normalize();
    }

    public static Vector PixelToView(EngineCamera camera, int pixelX, int pixelY)
    {
        Vector viewPoint = default;
        viewPoint.X = (pixelX - camera.CenterX) / camera.PixelsPerUnitX * camera.NearClip;
        viewPoint.Y = (pixelY - camera.CenterY) / camera.PixelsPerUnitY * camera.NearClip;
        viewPoint.Z = -camera.NearClip;
        return viewPoint;
    }

    public static Vector PixelToWorld(EngineCamera camera, int pixelX, int pixelY)
    {
        Vector viewPoint = PixelToView(camera, pixelX, pixelY);
        return camera.Transform.Orientation * viewPoint;
    }

    public static void PixelDirection(ref Vector direction)
    {
        direction = PixelToWorld(WindowManager.Camera, Mouse.Position.X, Mouse.Position.Y);
        direction.Normalize();
    }
}
