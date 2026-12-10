
namespace Liberty.Client;
using static Liberty.Client.StaticDockingCamera_cpp;

public partial class StaticDockingCamera
{
    public StaticDockingCamera()
    {
        fading = false;
        duration = 0.0f;
        elapsed = 0.0f;
    }

    public override bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        bool result = base.activate(pane);
        Letterbox_Set(1.0f, 3.0f);
        fading = false;
        return result;
    }

    public override void deactivate()
    {
        base.deactivate();
        Letterbox_Set(0.0f, 3.0f);
        fading = false;
    }

    public override void set_target(IObjRW? @object)
    {
        HUD_ResetDirection();
        HUD_StrafeBurst(0);
        target.CopyFrom(@object);
    }

    public override void update(float dt)
    {
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            Vector position = player.get_position();
            Matrix3 orientation = LookMatrixYup(position - Position);
            set_transform(new Transform(orientation, Position));
        }

        if (fading)
        {
            elapsed += dt;
            if (duration - elapsed < fadeTime)
            {
                fading = false;
                FadeToBlack_FadeOut();
            }
        }
    }

    public void fade_out(float time)
    {
        fading = true;
        duration = time;
        elapsed = 0.1f;
    }
}

internal static partial class StaticDockingCamera_cpp
{
}
