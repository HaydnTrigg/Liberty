namespace Liberty.Game.Content;

public class TimerTrigger : StateTrigger
{
    public float Time;

    public TimerTrigger(uint id, uint receiver, float time) : base(id, receiver, true, 1.0f)
    {
        this.Time = time;
    }

    public override void OnWait(StateMachineEvent? @event, int state)
    {
        if (state != (int)TriggerState.TriggerWait)
        {
            return;
        }

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            StateMachineMessage timeout = new(IStateMachine.TimeoutMessage);
            SendDelayedMessageToSelf(timeout, Time, SmMessageScope.CurrentState, 0);
            return;
        }

        if (StateMachineEvents.GetStateMessage(@event, GetState(), IStateMachine.TimeoutMessage) == null)
        {
            return;
        }
        SetState((int)TriggerState.TriggerFire);
    }
}
