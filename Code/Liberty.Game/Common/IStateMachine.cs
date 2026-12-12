namespace Liberty.Game.Common;

public interface IStateMachine
{
    StateMachineState StateMachineState { get; }

    ref int CurrentState => ref StateMachineState._currentState;

    ref bool StateChangePending => ref StateMachineState._stateChangePending;

    void Delete();

    void Process(StateMachineEvent? @event);

    bool HandleEvent(StateMachineEvent? @event, int state);

    void HandleStateChange();

    int GetState();

    static int GetState(IStateMachine self)
    {
        return self.CurrentState;
    }

    static int GetNextState(IStateMachine self)
    {
        return self.StateMachineState._nextState;
    }

    void Start();

    static bool IsStateChangePending(IStateMachine self)
    {
        return self.StateChangePending;
    }

    static void CompleteStateChange(IStateMachine self)
    {
        self.CurrentState = self.StateMachineState._nextState;
        self.StateChangePending = false;
    }

    public const int AnyState = -1;

    static void Construct(IStateMachine self)
    {
        self.CurrentState = 0;
        self.StateMachineState._nextState = 0;
        self.StateChangePending = false;
    }

    static void Start(IStateMachine self)
    {
        StateMachineEvent @event = new(StateMachineEventType.Enter);
        self.Process(@event);
    }

    static void SetState(IStateMachine self, int state)
    {
        if (state != self.CurrentState)
        {
            self.StateMachineState._nextState = state;
            self.StateChangePending = true;
        }
    }

    static void Process(IStateMachine self, StateMachineEvent? @event)
    {
        if (!self.HandleEvent(@event, self.CurrentState))
        {
            self.HandleEvent(@event, AnyState);
        }
        self.HandleStateChange();
    }

    static void HandleStateChange(IStateMachine self)
    {
        while (self.StateChangePending)
        {
            StateMachineEvent exitEvent = new(StateMachineEventType.Exit);
            self.HandleEvent(exitEvent, self.CurrentState);
            self.CurrentState = self.StateMachineState._nextState;
            self.StateChangePending = false;
            StateMachineEvent enterEvent = new(StateMachineEventType.Enter);
            self.HandleEvent(enterEvent, self.CurrentState);
        }
    }

    public const uint TimeoutMessage = 2;
}
