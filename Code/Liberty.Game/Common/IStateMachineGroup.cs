using System.Collections.Generic;

namespace Liberty.Game.Common;

public interface IStateMachineGroup : IStateMachineMessageHandler
{
    StateMachineGroupState StateMachineGroupState { get; }

    LinkedList<IStateMachineMessageHandler?> Machines => StateMachineGroupState._machines;

    List<LinkedListNode<IStateMachineMessageHandler?>> Dying => StateMachineGroupState._dying;

    void RemoveStateMachine(IStateMachineMessageHandler? machine);

    void RemoveDyingMachines();

    static void Construct(IStateMachineGroup self, MessageRouter? router)
    {
        IStateMachineMessageHandler.Construct(self, router);
    }

    static void Destruct(IStateMachineGroup self)
    {
        while (self.Machines.First is LinkedListNode<IStateMachineMessageHandler?> node)
        {
            node.Value!.Delete();
            self.Machines.Remove(node);
        }
        IStateMachineMessageHandler.Destruct(self);
    }

    static void AddStateMachine(IStateMachineGroup self, IStateMachineMessageHandler? machine)
    {
        self.Machines.AddLast(machine);
        machine!.Start();
    }

    static void RemoveStateMachine(IStateMachineGroup self, IStateMachineMessageHandler? machine)
    {
        for (LinkedListNode<IStateMachineMessageHandler?>? node = self.Machines.First; node != null; node = node.Next)
        {
            if (node.Value == machine)
            {
                self.Dying.Add(node);
                return;
            }
        }
    }

    static void RemoveStateMachine(IStateMachineGroup self, uint id)
    {
        self.RemoveStateMachine((IStateMachineMessageHandler?)self.Router!.FindHandler(id));
    }

    static void Process(IStateMachineGroup self, StateMachineEvent? @event)
    {
        IStateMachine.Process(self, @event);
        self.RemoveDyingMachines();
        if (@event!.GetEventType() != StateMachineEventType.Message)
        {
            for (LinkedListNode<IStateMachineMessageHandler?>? node = self.Machines.First; node != null; node = node.Next)
            {
                node.Value!.Process(@event);
            }
            self.RemoveDyingMachines();
        }
    }

    static void RemoveDyingMachines(IStateMachineGroup self)
    {
        while (self.Dying.Count != 0)
        {
            LinkedListNode<IStateMachineMessageHandler?> node = self.Dying[0];
            node.Value!.Delete();
            self.Machines.Remove(node);
            self.Dying.RemoveAt(0);
        }
    }
}
