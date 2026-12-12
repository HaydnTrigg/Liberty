using System.Collections.Generic;

namespace Liberty.Game.Common;

public class StateMachineGroupState
{
    internal LinkedList<IStateMachineMessageHandler?> _machines = [];
    internal List<LinkedListNode<IStateMachineMessageHandler?>> _dying = [];
}
