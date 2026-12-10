
namespace Liberty.Game.Common;

public partial interface StateMachineGroup : StateMachineMessageHandler
{
    StateMachineGroup_State StateMachineGroup_state { get; }

    ref StdList<StateMachineMessageHandler?> machines => ref StateMachineGroup_state.machines;

    ref StdList<StdList<StateMachineMessageHandler?>.Iterator> dying => ref StateMachineGroup_state.dying;

    void add_state_machine(StateMachineMessageHandler? machine);

    void remove_state_machine(StateMachineMessageHandler? machine);

    void remove_state_machine(uint id);

    void remove_dying_machines();
}

public partial class StateMachineGroup_State
{
    internal StdList<StateMachineMessageHandler?> machines = new();
    internal StdList<StdList<StateMachineMessageHandler?>.Iterator> dying = new();
}
