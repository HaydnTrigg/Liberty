namespace Liberty.Game.Content.Encounters;

public abstract class EncounterObjectMachine : IStateMachineMessageHandler
{
    public EncounterObjectMachine(uint owner)
    {
        MessageHandlerState = new(ContentModule.Current.RequiredMessageRouter);
        IStateMachineMessageHandler.Construct(this);
        this.Owner = owner;
    }

    public uint Owner;

    public StateMachineState StateMachineState { get; } = new();

    public MessageHandlerState MessageHandlerState { get; }

    public abstract bool HandleEvent(StateMachineEvent @event, int state);

    public virtual void Process(StateMachineEvent @event) => IStateMachine.Process(this, @event);
    public virtual void HandleStateChange() => IStateMachine.HandleStateChange(this);
    public int GetState() => IStateMachine.GetState(this);
    public void Start() => IStateMachine.Start(this);
    public virtual void SendImmediateMessage(StateMachineMessage message, uint receiver) =>
        IMessageHandler.SendImmediateMessage(this, message, receiver);
    public uint GetId() => IMessageHandler.GetId(this);
    public virtual void ReceiveMessage(StateMachineMessage? message) =>
        IStateMachineMessageHandler.ReceiveMessage(this, message);

    protected virtual void Destruct()
    {
        IStateMachineMessageHandler.Destruct(this);
    }

    public void Delete() => Destruct();
}
