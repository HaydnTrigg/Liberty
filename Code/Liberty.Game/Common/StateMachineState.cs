namespace Liberty.Game.Common;

public class StateMachineState
{
    internal int _currentState;
    internal int _nextState;
    internal bool _stateChangePending;
}
