using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class ShipHealthTrigger : StateTrigger
{
    public ShipHealthTrigger(uint id, uint receiver, EncounterObjectList? ships, int percent, int role) : base(id, receiver, true, 1.0f)
    {
        this.Ships = ships;
        this.Percent = percent;
        this.Role = role;
    }

    public EncounterObjectList? Ships;
    public int Percent;
    public int Role;

    public override void OnWait(StateMachineEvent? @event, int state)
    {
        if (state != 1)
        {
            return;
        }

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            int health = LowestHealth();
            if (health != -1 && health <= Percent)
            {
                SetState(2);
            }
            return;
        }

        DamageMessage? hit = (DamageMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.Damage);
        if (hit != null)
        {
            foreach (EncounterObject? ship in Ships!)
            {
                if (ship!.Object == hit.Object)
                {
                    if (((EncounterShip)ship).Role == Role)
                    {
                        float health = 0.0f;
                        float maxHealth = 0.0f;
                        SpaceObjects.GetHealth(ship.Object, ref health, ref maxHealth);
                        if (FloatToInt(hit.RelativeDamage * -100.0f) - FloatToInt(health / maxHealth * -100.0f) <
                            Percent)
                        {
                            SetObject(ship.Object);
                            SetState(2);
                        }
                    }
                    break;
                }
            }
            return;
        }
    }

    public int LowestHealth()
    {
        int lowest = -1;
        foreach (EncounterObject? ship in Ships!)
        {
            if (ship!.Hostile && ship.State == EncounterObjectState.Alive && ((EncounterShip)ship).Role == Role)
            {
                float health = 0.0f;
                float maxHealth = 0.0f;
                SpaceObjects.GetHealth(ship.Object, ref health, ref maxHealth);

                int percent = FloatToInt(health / maxHealth * 100.0f);
                if (lowest == -1 || percent < lowest)
                {
                    lowest = percent;
                }
            }
        }
        return lowest;
    }
}
