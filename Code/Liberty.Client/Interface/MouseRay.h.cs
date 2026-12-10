
namespace Liberty.Client;

public static partial class Globals
{
    public static Vector ScreenToWorld(EngineCamera camera, float x, float y)
    {
        Vector v = camera.screen_to_view(x, y);
        return camera.transform.Orientation * v;
    }

    public static bool WorldToPixel(in Vector point, ref global::Liberty.Platform.Interop.Point pixel)
    {
        Vector screen = default;
        if (!interfaceCamera.vector_to_screen(ref screen, point))
        {
            return false;
        }
        pixel.X = FloatToInt(global::System.MathF.Floor(screen.X + 0.5f));
        pixel.Y = FloatToInt(global::System.MathF.Floor(screen.Y + 0.5f));
        return true;
    }

    public static void MouseDirection(ref Vector dir)
    {
        dir = ScreenToWorld(interfaceCamera, (float)MousePosition.X, (float)MousePosition.Y);
        dir.Normalize();
    }

    public static Vector PixelToView(EngineCamera camera, int x, int y)
    {
        Vector v = default;
        v.X = (x - camera.center_x) / camera.hpc * camera.znear;
        v.Y = (y - camera.center_y) / camera.vpc * camera.znear;
        v.Z = -camera.znear;
        return v;
    }

    public static Vector PixelToWorld(EngineCamera camera, int x, int y)
    {
        Vector v = PixelToView(camera, x, y);
        return camera.transform.Orientation * v;
    }

    public static void PixelDirection(ref Vector dir)
    {
        dir = PixelToWorld(interfaceCamera, MousePosition.X, MousePosition.Y);
        dir.Normalize();
    }
}
