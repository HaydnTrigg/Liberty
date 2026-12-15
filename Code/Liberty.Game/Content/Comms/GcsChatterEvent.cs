using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsChatterEvent : GcsEvent
{
    public GcsChatterEvent(SystemInfo? system, NpcShip npc) : base(system)
    {
        this.Npc = npc;
        Topic = GcsChatterTopic.SmallTalk;
    }

    public override GcsEventKind GetEventType()
    {
        return GcsEventKind.Chatter;
    }

    public NpcShip Npc;

    public GcsChatterTopic Topic;
}
