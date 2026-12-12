namespace Liberty.Game.Content.Encounters;

public class ShipCountTrigger : StateTrigger
{
    public ShipCountTrigger(uint id, uint receiver, EncounterObjectList? ships, int count) : base(id, receiver, true, 1.0f)
    {
        this.Ships = ships;
        this.Count = count;
    }

    public EncounterObjectList? Ships;
    public int Count;

    public override void OnWait(StateMachineEvent? @event, int state)
    {
        if (state != 1)
        {
            return;
        }

        if (StateMachineEvents.IsEnterEvent(@event) || StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.ObjectDestroyed) != null)
        {
            if (CountShips() <= Count)
            {
                SetState(2);
            }
            return;
        }
    }

    public int CountShips()
    {
        int alive = 0;
        foreach (EncounterObject? ship in Ships!)
        {
            if (ship!.Hostile && ship.State == EncounterObjectState.Alive)
            {
                alive++;
            }
        }
        return alive;
    }
}
