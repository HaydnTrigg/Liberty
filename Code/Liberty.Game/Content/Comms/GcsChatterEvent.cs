using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsChatterEvent : GcsEvent
{
    public GcsChatterEvent(SystemInfo? system, NpcShip? npc) : base(system)
    {
        this.Npc = npc;
        Topic = 0;
    }

    public override int GetEventType()
    {
        return 25;
    }

    public NpcShip? Npc;

    public int Topic;
}
