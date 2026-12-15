using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsScanEvent : GcsEvent
{
    public GcsScanEvent(SystemInfo? system, GcsEventKind kind, ObjectId scanner) : base(system)
    {
        this.Kind = kind;
        Scanner = scanner;
        LootTaker = ObjectId.None;
    }

    public GcsScanEvent(SystemInfo? system, GcsEventKind kind, ObjectId scanner, ObjectId target, ObjectId lootTaker) : base(system)
    {
        this.Kind = kind;
        Scanner = scanner;
        this.Target = target;
        LootTaker = lootTaker;
    }

    public override GcsEventKind GetEventType()
    {
        return Kind;
    }

    public GcsEventKind Kind;

    public ObjectId Scanner;

    public ObjectId Target;

    public ObjectId LootTaker;
}
