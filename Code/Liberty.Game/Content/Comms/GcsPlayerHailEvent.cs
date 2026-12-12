using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsPlayerHailEvent : GcsEvent
{
    public GcsPlayerHailEvent(SystemInfo? system) : base(system)
    {
        Player = null;
        Npc = null;
    }

    public override int GetEventType()
    {
        return 5;
    }

    public ContentPlayer? Player;

    public NpcShip? Npc;
}
