using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.MissionScripts;

public class MissionGreetNag : MissionNag
{
    public MissionGreetNag()
    {
        Events.Add(typeof(LaunchCompleteMessage));
    }

    public override void HandleEvent(ControllerMessage message)
    {
        if (message is not LaunchCompleteMessage launch)
        {
            return;
        }

        SystemInfo? info = SystemInfo.Get(System);
        ContentPlayer? player = ContentPlayer.Find(Client);

        if (Speaker.IsValid && info != null && player != null && player.GetShipId() == launch.Ship &&
            player.GetShipId().IsValid)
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
