using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content;

public class TimerTrigger : StateTrigger
{
    public float Time;

    public TimerTrigger(BattleTrigger id, uint receiver, float time) : base(id, receiver, true, 1.0f)
    {
        this.Time = time;
    }

    public override void OnWait(StateMachineEvent @event, TriggerState state)
    {
        if (state != TriggerState.TriggerWait)
        {
            return;
        }

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            TimeoutStateMessage timeout = new();
            SendDelayedMessageToSelf(timeout, Time, SmMessageScope.CurrentState, 0);
            return;
        }

        if (StateMachineEvents.GetStateMessage<TimeoutStateMessage>(@event, GetState()) == null)
        {
            return;
        }
        SetState(TriggerState.TriggerFire);
    }
}
