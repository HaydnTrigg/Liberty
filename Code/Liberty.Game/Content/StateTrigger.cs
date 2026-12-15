using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content;

public abstract class StateTrigger : IStateMachineMessageHandler
{
    public abstract void OnWait(StateMachineEvent @event, TriggerState state);

    public uint Receiver;
    public ObjectId Ship;
    public int Group;
    public bool Once;
    public float Delay;
    public double FireTime;
    public BattleTrigger Id;

    public StateMachineState StateMachineState { get; } = new();

    public MessageHandlerState MessageHandlerState { get; }

    public virtual void Process(StateMachineEvent @event) => IStateMachine.Process(this, @event);
    public virtual void HandleStateChange() => IStateMachine.HandleStateChange(this);
    public int GetState() => IStateMachine.GetState(this);
    public void Start() => IStateMachine.Start(this);
    public void SetState(TriggerState state) => IStateMachine.SetState(this, (int)state);
    public virtual void SendDelayedMessage(StateMachineMessage message, float delay, uint receiver) =>
        IMessageHandler.SendDelayedMessage(this, message, delay, receiver);
    public uint GetId() => IMessageHandler.GetId(this);
    public virtual void ReceiveMessage(StateMachineMessage? message) =>
        IStateMachineMessageHandler.ReceiveMessage(this, message);
    public void SendDelayedMessageToSelf(StateMachineMessage message, float delay, SmMessageScope scope, int state) =>
        IStateMachineMessageHandler.SendDelayedMessageToMe(this, message, delay, scope, state);

    protected virtual void Destruct()
    {
        IStateMachineMessageHandler.Destruct(this);
    }

    public void Delete() => Destruct();

    public StateTrigger(BattleTrigger id, uint receiver, bool once, float delay)
    {
        MessageHandlerState = new(ContentModule.Current.RequiredMessageRouter);
        IStateMachineMessageHandler.Construct(this);
        this.Receiver = receiver;
        this.Once = once;
        this.Delay = delay;
        this.Id = id;
    }

    public virtual bool HandleEvent(StateMachineEvent @event, int state)
    {
        TriggerState current = (TriggerState)state;
        switch (current)
        {
            case TriggerState.TriggerStart:
                OnStart(@event, current);
                break;
            case TriggerState.TriggerWait:
                OnWait(@event, current);
                break;
            case TriggerState.TriggerFire:
                OnFire(@event, current);
                break;
            case TriggerState.TriggerDelay:
                OnDelay(@event, current);
                break;
            case TriggerState.TriggerDone:
                OnDone();
                break;
        }
        return false;
    }

    public virtual void OnStart(StateMachineEvent @event, TriggerState state)
    {
        if (state != TriggerState.TriggerStart || !StateMachineEvents.IsEnterEvent(@event))
        {
            return;
        }
        SetState(TriggerState.TriggerWait);
    }

    public virtual void OnFire(StateMachineEvent @event, TriggerState state)
    {
        if (state != TriggerState.TriggerFire || !StateMachineEvents.IsEnterEvent(@event))
        {
            return;
        }

        Fire();
        if (Once)
        {
            SetState(TriggerState.TriggerDone);
        }
        else if (Delay > 0.0f)
        {
            SetState(TriggerState.TriggerDelay);
        }
        else
        {
            SetState(TriggerState.TriggerWait);
        }
    }

    public virtual void OnDelay(StateMachineEvent @event, TriggerState state)
    {
        if (state != TriggerState.TriggerDelay || !IsHeartbeat(@event))
        {
            return;
        }
        if (Delay < GameSupport.GetTimeDifference(GameSupport.GetGameTime(), FireTime))
        {
            SetState(TriggerState.TriggerWait);
        }
    }

    public virtual void OnDone()
    {
    }

    public virtual void Fire()
    {
        FireTime = GameSupport.GetGameTime();

        TriggerMessage message = new(Id, FireTime != ContentTime.NotSet && Once, Ship, Group);
        SendDelayedMessage(message, 0.01f, Receiver);
    }

    public enum TriggerState
    {
        TriggerStart,
        TriggerWait,
        TriggerFire,
        TriggerDelay,
        TriggerDone,
    }

    internal static bool IsHeartbeat(StateMachineEvent @event)
    {
        return @event.GetEventType() == StateMachineEventType.User &&
            ((ControllerEvent)@event).Message is HeartbeatMessage;
    }

    internal static bool GetPlayerDistance(ContentPlayer player, SystemId system, in Vector position, ref float distanceSquared)
    {
        if (player.GetShip() == null || player.RequiredSystem.GetId() != system)
        {
            return false;
        }
        distanceSquared = (player.RequiredShip.GetPosition() - position).MagnitudeSquared();
        return true;
    }
}
