namespace Liberty.Game.Content.Encounters;

public class ShipCountTrigger : StateTrigger
{
    public ShipCountTrigger(BattleTrigger id, uint receiver, EncounterObjectList ships, int count) : base(id, receiver, true, 1.0f)
    {
        this.Ships = ships;
        this.Count = count;
    }

    public EncounterObjectList Ships;
    public int Count;

    public override void OnWait(StateMachineEvent @event, TriggerState state)
    {
        if (state != TriggerState.TriggerWait)
        {
            return;
        }

        if (StateMachineEvents.IsEnterEvent(@event) || StateMachineEvents.GetControllerMessage<ObjectDestroyedMessage>(@event) != null)
        {
            if (CountShips() <= Count)
            {
                SetState(TriggerState.TriggerFire);
            }
            return;
        }
    }

    public int CountShips()
    {
        int alive = 0;
        foreach (EncounterObject? ship in Ships)
        {
            if (ship.Hostile && ship.State == EncounterObjectState.Alive)
            {
                alive++;
            }
        }
        return alive;
    }
}
