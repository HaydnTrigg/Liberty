using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsPlayerHailEvent : GcsEvent
{
    public GcsPlayerHailEvent(SystemInfo system, ContentPlayer player, NpcShip npc) : base(system)
    {
        Player = player;
        Npc = npc;
    }

    public override GcsEventKind GetEventType()
    {
        return GcsEventKind.PlayerHail;
    }

    public ContentPlayer Player;

    public NpcShip Npc;
}
