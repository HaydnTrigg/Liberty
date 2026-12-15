using System.Collections.Generic;

namespace Liberty.Game.Content;

public abstract class TriggerGroup : IStateMachineGroup
{
    protected void RemoveAll(List<uint> ids)
    {
        while (ids.Count > 0)
        {
            RemoveStateMachineById(ids[0]);
            ids.RemoveAt(0);
        }
    }

    protected List<uint> Triggers = new();
    protected List<uint> StateTriggers = new();

    public StateMachineGroupState StateMachineGroupState { get; } = new();

    public StateMachineState StateMachineState { get; } = new();

    public MessageHandlerState MessageHandlerState { get; }

    public abstract bool HandleEvent(StateMachineEvent @event, int state);

    public virtual void Process(StateMachineEvent @event) => IStateMachineGroup.Process(this, @event);
    public int GetState() => IStateMachine.GetState(this);
    public int GetNextState() => IStateMachine.GetNextState(this);
    public void Start() => IStateMachine.Start(this);
    public void SetState(int state) => IStateMachine.SetState(this, state);
    public bool IsStateChangePending() => IStateMachine.IsStateChangePending(this);
    public void CompleteStateChange() => IStateMachine.CompleteStateChange(this);
    public virtual void SendImmediateMessage(StateMachineMessage message, uint receiver) =>
        IMessageHandler.SendImmediateMessage(this, message, receiver);
    public virtual void SendDelayedMessage(StateMachineMessage message, float delay, uint receiver) =>
        IMessageHandler.SendDelayedMessage(this, message, delay, receiver);
    public uint GetId() => IMessageHandler.GetId(this);
    public virtual void ReceiveMessage(StateMachineMessage? message) =>
        IStateMachineMessageHandler.ReceiveMessage(this, message);
    public void SendDelayedMessageToSelf(StateMachineMessage message, float delay, SmMessageScope scope, int state) =>
        IStateMachineMessageHandler.SendDelayedMessageToMe(this, message, delay, scope, state);
    public virtual void AddStateMachine(IStateMachineMessageHandler machine) =>
        IStateMachineGroup.AddStateMachine(this, machine);
    public virtual void RemoveStateMachine(IStateMachineMessageHandler? machine) =>
        IStateMachineGroup.RemoveStateMachine(this, machine);
    public virtual void RemoveStateMachineById(uint id) => IStateMachineGroup.RemoveStateMachine(this, id);
    public void RemoveDyingMachines() => IStateMachineGroup.RemoveDyingMachines(this);

    public TriggerGroup(MessageRouter router)
    {
        MessageHandlerState = new(router);
        IStateMachineGroup.Construct(this);
    }

    protected virtual void Destruct()
    {
        RemoveAll(Triggers);
        RemoveAll(StateTriggers);
        IStateMachineGroup.Destruct(this);
    }

    public void Delete() => Destruct();

    public virtual void HandleStateChange()
    {
        while (IsStateChangePending())
        {
            StateMachineEvent exitEvent = new(StateMachineEventType.Exit);
            HandleEvent(exitEvent, GetState());
            RemoveAll(StateTriggers);

            CompleteStateChange();

            StateMachineEvent enterEvent = new(StateMachineEventType.Enter);
            HandleEvent(enterEvent, GetState());
        }
    }

    public void RemoveTrigger(uint id)
    {
        RemoveStateMachineById(id);

        if (StateTriggers.RemoveAll(trigger => trigger == id) > 0)
        {
            return;
        }
        Triggers.RemoveAll(trigger => trigger == id);
    }

    public void AddStateTrigger(IStateMachineMessageHandler machine)
    {
        AddStateMachine(machine);
        StateTriggers.Add(machine.GetId());
    }

    public void AddTrigger(IStateMachineMessageHandler machine)
    {
        AddStateMachine(machine);
        Triggers.Add(machine.GetId());
    }
}
