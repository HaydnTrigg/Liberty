
namespace Liberty.Client;
using static Liberty.Client.StaticCamera_cpp;

public partial class StaticCamera
{
    public override bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        bool result = base.activate(pane);
        Letterbox_Set(1.0f, 3.0f);
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            Globals.g_pServer!.SPRequestInvincibility(player.get_id(), true, INVINCIBILITY_CUT_SCENE, clientID);
        }
        return result;
    }

    public override void deactivate()
    {
        base.deactivate();
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            Globals.g_pServer!.SPRequestInvincibility(player.get_id(), false, INVINCIBILITY_CUT_SCENE, clientID);
        }
        Letterbox_Set(0.0f, 3.0f);
    }

    public override bool handle_key_event(global::System.ReadOnlySpan<int> @event)
    {
        if (@event[0] == USER_CANCEL)
        {
            Space_SetCamera("player");
        }
        return false;
    }
}

internal static partial class StaticCamera_cpp
{
}
