using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial interface StateMachineGroup : StateMachineMessageHandler
{
    StateMachineGroup_State StateMachineGroup_state { get; }

    LinkedList<StateMachineMessageHandler?> machines => StateMachineGroup_state.machines;

    List<LinkedListNode<StateMachineMessageHandler?>> dying => StateMachineGroup_state.dying;

    void remove_state_machine(StateMachineMessageHandler? machine);

    void remove_dying_machines();
}

public partial class StateMachineGroup_State
{
    internal LinkedList<StateMachineMessageHandler?> machines = [];
    internal List<LinkedListNode<StateMachineMessageHandler?>> dying = [];
}
