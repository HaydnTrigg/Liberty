using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class StaticCamera : GameCamera
{
    public override bool Activate(global::Liberty.Engine.Cameras.ViewPane pane)
    {
        bool result = base.Activate(pane);
        Letterbox.Set(1.0f, 3.0f);
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
        {
            ClientMain.Server.RequestInvincibility(player.GetId(), true, InvincibilityReason.CutScene, Player.ClientId);
        }
        return result;
    }

    public override void Deactivate()
    {
        base.Deactivate();
        ClientGameObject? player = Space.GetPlayer();
        if (player != null)
        {
            ClientMain.Server.RequestInvincibility(player.GetId(), false, InvincibilityReason.CutScene, Player.ClientId);
        }
        Letterbox.Set(0.0f, 3.0f);
    }

    public override bool HandleKeyEvent(global::System.ReadOnlySpan<UserCommand> @event)
    {
        if (@event[0] == UserCommand.Cancel)
        {
            Space.SetView("player");
        }
        return false;
    }
}
