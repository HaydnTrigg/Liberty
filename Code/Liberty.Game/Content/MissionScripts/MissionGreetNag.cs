using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.MissionScripts;

public class MissionGreetNag : MissionNag
{
    public MissionGreetNag()
    {
        Events.Add((uint)ControllerMessage.LaunchComplete);
    }

    public override void HandleEvent(int @event, object? data)
    {
        ShipEventMessage launch = (ShipEventMessage)data!;
        SystemInfo? info = SystemInfo.Get(System);
        ContentPlayer? player = ContentPlayer.Find(Client);

        if (!NicknameId.IsNull(Speaker) && info != null && player != null && player.GetShipId() == launch.Ship &&
            !NicknameId.IsNull(player.GetShipId()))
        {
            NpcShip? npc = info.FindNpcShip(Speaker);
            if (npc != null)
            {
                if (npc.IsInCombat())
                {
                    Say("nag_greet_combat");
                }
                else
                {
                    Say("nag_greet_normal");
                }
            }
        }
    }
}
