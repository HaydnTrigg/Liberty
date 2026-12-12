using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class WindowButton : WindowObject
{
    public WindowButton()
    {
        MouseOver = false;
        Angle = 0.0f;
        Speed = 180.0f;
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
        Base = Transform;
        Object.SetTransform(Transform);
        Object.UpdateInstance();
    }

    public override void MoveTo(in Vector position)
    {
        Transform.Translation = position;
        Base.Translation = position;
        Transform = Base;
        Object.SetTransform(Transform);
        Object.UpdateInstance();
    }

    public override void OnMouseOver(in Vector mouse)
    {
        MouseOver = HitTest(mouse);
    }

    public override void OnMouseLeave(in Vector mouse)
    {
        MouseOver = false;
    }

    public Transform Base = Transform.Identity;

    public bool MouseOver;

    public float Angle;

    public float Speed;

    public override bool HitTest(in Vector mouse)
    {
        global::Liberty.Engine.Cameras.ViewPane screenBounds = new();
        if (!GetScreenBounds(Object, ref screenBounds))
            return false;

        float mouseX = (float)Mouse.Position.X;
        float mouseY = (float)Mouse.Position.Y;
        return mouseX >= screenBounds.Left && mouseX <= screenBounds.Right && mouseY >= screenBounds.Top && mouseY <= screenBounds.Bottom;
    }

    public override void Update()
    {
        float step = (float)FrameTiming.GetDelta();
        if (Speed > 0.0f)
        {
            step *= Speed;
            if (MouseOver)
            {
                Angle += step;
            }
            else if (Angle > 180.0f)
            {
                Angle += step * 2.0f;
                if (Angle > 359.0f)
                    Angle = 0.0f;
            }
            else
            {
                Angle -= step * 2.0f;
                if (Angle < 1.0f)
                    Angle = 0.0f;
            }
        }

        if (Angle >= 360.0f)
            Angle -= 360.0f;
        else if (Angle <= -360.0f)
            Angle += 360.0f;

        Transform = new Transform(Base.Orientation * OrientationMatrices.FromYawPitchRoll(new Vector(0.0f, Angle, 0.0f)), Base.Translation);
        Object.SetTransform(Transform);
        Object.UpdateInstance();

        UpdateOwn();
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.NeuroNet))
            return;

        if (Visible)
        {
            Object.Draw(WindowManager.Camera, false, 1.0f, 0);
        }
        if (Child != null)
            DrawOwn();
    }

    internal static bool GetScreenBounds(Object3D @object, ref global::Liberty.Engine.Cameras.ViewPane bounds)
    {
        if (!@object.IsValid())
            return false;

        float radius;
        Vector center;
        EngineHost.Engine.GetInstanceBoundingSphere(@object.GetInstance(), global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center += EngineHost.Engine.GetPosition(@object.GetInstance());

        return ScreenProjection.GetBoundingRectangle(WindowManager.Camera, center, radius, ref bounds);
    }
}
