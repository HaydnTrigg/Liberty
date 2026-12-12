using Liberty.Game.Content.Players;

namespace Liberty.Game.Content;

public abstract class StateTrigger : IStateMachineMessageHandler
{
    public abstract void OnWait(StateMachineEvent? @event, int state);

    public uint Receiver;
    public uint Object;
    public bool Once;
    public float Delay;
    public double FireTime;
    public uint Id;

    public StateMachineState StateMachineState { get; } = new();

    public MessageHandlerState MessageHandlerState { get; } = new();

    public virtual void Process(StateMachineEvent? @event) => IStateMachine.Process(this, @event);
    public virtual void HandleStateChange() => IStateMachine.HandleStateChange(this);
    public int GetState() => IStateMachine.GetState(this);
    public void Start() => IStateMachine.Start(this);
    public void SetState(int state) => IStateMachine.SetState(this, state);
    public virtual void SendDelayedMessage(StateMachineMessage? message, float delay, uint receiver) =>
        IMessageHandler.SendDelayedMessage(this, message, delay, receiver);
    public uint GetId() => IMessageHandler.GetId(this);
    public virtual void ReceiveMessage(StateMachineMessage? message) =>
        IStateMachineMessageHandler.ReceiveMessage(this, message);
    public void SendDelayedMessageToSelf(StateMachineMessage? message, float delay, SmMessageScope scope, int state) =>
        IStateMachineMessageHandler.SendDelayedMessageToMe(this, message, delay, scope, state);

    protected virtual void Destruct()
    {
        IStateMachineMessageHandler.Destruct(this);
    }

    public void Delete() => Destruct();

    public StateTrigger(uint id, uint receiver, bool once, float delay)
    {
        IStateMachineMessageHandler.Construct(this, ContentModule.Current._messageRouter);
        this.Receiver = receiver;
        Object = 0;
        this.Once = once;
        this.Delay = delay;
        this.Id = id;
    }

    public virtual void SetObject(uint @object)
    {
        this.Object = @object;
    }

    public virtual bool HandleEvent(StateMachineEvent? @event, int state)
    {
        switch (state)
        {
            case (int)TriggerState.TriggerStart:
                OnStart(@event, state);
                break;
            case (int)TriggerState.TriggerWait:
                OnWait(@event, state);
                break;
            case (int)TriggerState.TriggerFire:
                OnFire(@event, state);
                break;
            case (int)TriggerState.TriggerDelay:
                OnDelay(@event, state);
                break;
            case (int)TriggerState.TriggerDone:
                OnDone();
                break;
        }
        return false;
    }

    public virtual void OnStart(StateMachineEvent? @event, int state)
    {
        if (state != (int)TriggerState.TriggerStart || !StateMachineEvents.IsEnterEvent(@event))
        {
            return;
        }
        SetState((int)TriggerState.TriggerWait);
    }

    public virtual void OnFire(StateMachineEvent? @event, int state)
    {
        if (state != (int)TriggerState.TriggerFire || !StateMachineEvents.IsEnterEvent(@event))
        {
            return;
        }

        Fire();
        if (Once)
        {
            SetState((int)TriggerState.TriggerDone);
        }
        else if (Delay > 0.0f)
        {
            SetState((int)TriggerState.TriggerDelay);
        }
        else
        {
            SetState((int)TriggerState.TriggerWait);
        }
    }

    public virtual void OnDelay(StateMachineEvent? @event, int state)
    {
        if (state != (int)TriggerState.TriggerDelay || !IsHeartbeat(@event))
        {
            return;
        }
        if (Delay < GameSupport.GetTimeDifference(GameSupport.GetGameTime(), FireTime))
        {
            SetState((int)TriggerState.TriggerWait);
        }
    }

    public virtual void OnDone()
    {
    }

    public virtual void Fire()
    {
        FireTime = GameSupport.GetGameTime();

        TriggerMessage message = new(Id, FireTime != ContentTime.NotSet && Once, Object);
        SendDelayedMessage(message, 0.01f, Receiver);
    }

    public enum TriggerState
    {
        TriggerStart = 0,
        TriggerWait = 1,
        TriggerFire = 2,
        TriggerDelay = 3,
        TriggerDone = 4,
    }

    internal static bool IsHeartbeat(StateMachineEvent? @event)
    {
        return @event!.GetEventType() == StateMachineEventType.User &&
            ((ControllerEvent)@event).Event == (int)ControllerMessage.Heartbeat;
    }

    internal static bool GetPlayerDistance(ContentPlayer? player, uint system, in Vector position, ref float distanceSquared)
    {
        if (player!.GetShip() == null || player.GetSystem()!.GetId() != system)
        {
            return false;
        }
        distanceSquared = (player.GetShip()!.GetPosition() - position).MagnitudeSquared();
        return true;
    }
}
