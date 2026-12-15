using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server;

namespace Liberty.Game.Content.Comms;

public class GcsCombatEvent : GcsCommEvent
{
    public GcsCombatEvent(SystemInfo? system, GcsEventKind kind) : base(system, ObjectId.None, ObjectId.None)
    {
        this.Kind = kind;
        Health = 0.0f;
    }

    public override GcsEventKind GetEventType()
    {
        return Kind;
    }

    public GcsEventKind Kind;

    public float Health;

    public CombatState CombatState;

    public ShipAi.IContentCallback.FleeReason FleeReason;
}
