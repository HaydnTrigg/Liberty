
namespace Liberty.Game.Content;
using static Liberty.Game.Content.EncounterMessages_cpp;

public partial class EncounterTimerMessage
{
    public EncounterTimerMessage(uint value) : base(MSG_ENCOUNTER_TIMER)
    {
        this.value = value;
    }

    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class EncounterEventMessage
{
    public EncounterEventMessage(uint value) : base(MSG_ENCOUNTER_EVENT)
    {
        this.value = value;
    }

    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class EncounterValueMessage
{
    public EncounterValueMessage(uint value) : base(MSG_SPAWN_GROUP)
    {
        this.value = value;
    }

    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class SolarStateMessage
{
    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class LootStateMessage
{
    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class LootPlayerMessage
{
    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class ShipStateMessage
{
    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class EncounterRuleMessage
{
    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

internal static partial class EncounterMessages_cpp
{
}
