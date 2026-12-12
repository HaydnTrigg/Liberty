using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatEvent : GcsCommEvent
{
    public GcsCombatEvent(SystemInfo? system, int kind) : base(system, 0, 0)
    {
        this.Kind = kind;
        Health = 0.0f;
        Detail = 0;
    }

    public override int GetEventType()
    {
        return Kind;
    }

    public int Kind;

    public float Health;

    public int Detail;
}
