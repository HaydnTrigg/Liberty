using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public static class RoomCamera
{
    public static BaseCamera? Create(Csys frame, ScreenRectangle rect, float fov, float znear, float zfar)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = ScreenRectangle.ToViewPane(rect);
        BaseCamera camera = new BaseCamera(pane);
        camera.SetFovx(fov);
        camera.SetAspect(rect.GetWidth(), rect.GetHeight());
        camera.Znear = znear;
        camera.UpdateFov();
        camera.Zfar = zfar;
        camera.SetPosition(frame.Position);
        camera.SetOrientation(frame.Orientation);
        return camera;
    }

    public static BaseCamera? CreateDefault()
    {
        Csys frame = new();
        frame.SetIdentity();
        return Create(frame, new ScreenRectangle(0, 0, DisplayManager.ScreenWidth, DisplayManager.ScreenHeight), 35.0f, 0.25f, 1000000.0f);
    }

    public static void Destroy(BaseCamera? camera)
    {
        camera?.Delete();
    }

    public static void SetPosition(BaseCamera? camera, in Vector position)
    {
        camera!.SetPosition(position);
    }

    public static void SetOrientation(BaseCamera? camera, in Matrix3 orientation)
    {
        camera!.SetOrientation(orientation);
    }

    public static void SetTransform(BaseCamera? camera, in Transform transform)
    {
        camera!.SetTransform(transform);
    }

    public static void SetFov(BaseCamera? camera, float fov)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = camera!.GetPane()!.Value;
        camera.SetFov(fov, pane.Right - pane.Left + 1, pane.Bottom - pane.Top + 1);
    }

    public static void SetZNear(BaseCamera? camera, float znear)
    {
        camera!.SetZnear(znear);
    }

    public static void SetZFar(BaseCamera? camera, float zfar)
    {
        camera!.SetZfar(zfar);
    }
}
