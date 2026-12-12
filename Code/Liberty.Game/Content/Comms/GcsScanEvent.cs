using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsScanEvent : GcsEvent
{
    public GcsScanEvent(SystemInfo? system, int kind, uint scanner) : base(system)
    {
        this.Kind = kind;
        Scanner = scanner;
        LootTaker = 0;
    }

    public GcsScanEvent(SystemInfo? system, int kind, uint scanner, uint target, uint lootTaker) : base(system)
    {
        this.Kind = kind;
        Scanner = scanner;
        this.Target = target;
        LootTaker = lootTaker;
    }

    public override int GetEventType()
    {
        return Kind;
    }

    public int Kind;

    public uint Scanner;

    public uint Target;

    public uint LootTaker;
}
