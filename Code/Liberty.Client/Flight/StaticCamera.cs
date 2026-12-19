using System;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;

namespace Liberty.Client.Flight;

public class StaticCamera : GameCamera
{
    public override bool Activate(ViewPane pane)
    {
        bool result = base.Activate(pane);
        Letterbox.Set(1.0f, 3.0f);
        if (Space.GetPlayer() is { } player)
        {
            ClientMain.Server.RequestInvincibility(player.GetId(), true, InvincibilityReason.CutScene, Player.ClientId);
        }
        return result;
    }

    public override void Deactivate()
    {
        base.Deactivate();
        if (Space.GetPlayer() is { } player)
        {
            ClientMain.Server.RequestInvincibility(player.GetId(), false, InvincibilityReason.CutScene, Player.ClientId);
        }
        Letterbox.Set(0.0f, 3.0f);
    }

    public override bool HandleKeyEvent(ReadOnlySpan<UserCommand> @event)
    {
        if (@event[0] == UserCommand.Cancel)
        {
            Space.SetView("player");
        }
        return false;
    }
}
