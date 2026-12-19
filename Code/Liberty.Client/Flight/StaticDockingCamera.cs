using Liberty.Client.Common;
using Liberty.Engine.Cameras;

namespace Liberty.Client.Flight;

public class StaticDockingCamera : GameCamera
{
    public bool Fading;
    public float Duration;
    public float Elapsed;

    public StaticDockingCamera()
    {
        Fading = false;
        Elapsed = 0.0f;
    }

    public override bool Activate(ViewPane pane)
    {
        bool result = base.Activate(pane);
        Letterbox.Set(1.0f, 3.0f);
        Fading = false;
        return result;
    }

    public override void Deactivate()
    {
        base.Deactivate();
        Letterbox.Set(0.0f, 3.0f);
        Fading = false;
    }

    public override void SetTarget(SpaceObject? @object)
    {
        PlayerControls.ResetDirection();
        PlayerControls.StrafeBurst(StrafeDirection.None);
        Target.CopyFrom(@object);
    }

    public override void Update(float delta)
    {
        if (Space.GetPlayer() is { } player)
        {
            Vector position = player.GetPosition();
            Matrix3 orientation = OrientationMatrices.LookYUp(position - Position);
            SetTransform(new Transform(orientation, Position));
        }

        if (Fading)
        {
            Elapsed += delta;
            if (Duration - Elapsed < ScreenFade.Duration)
            {
                Fading = false;
                ScreenFade.FadeOut();
            }
        }
    }

    public void FadeOut(float seconds)
    {
        Fading = true;
        Duration = seconds;
        Elapsed = 0.1f;
    }
}
