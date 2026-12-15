using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class ShipHealthTrigger : StateTrigger
{
    public ShipHealthTrigger(BattleTrigger id, uint receiver, EncounterObjectList ships, int percent, EncounterShipRole role) : base(id, receiver, true, 1.0f)
    {
        this.Ships = ships;
        this.Percent = percent;
        this.Role = role;
    }

    public EncounterObjectList Ships;
    public int Percent;
    public EncounterShipRole Role;

    public override void OnWait(StateMachineEvent @event, TriggerState state)
    {
        if (state != TriggerState.TriggerWait)
        {
            return;
        }

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            int health = LowestHealth();
            if (health != -1 && health <= Percent)
            {
                SetState(TriggerState.TriggerFire);
            }
            return;
        }

        DamageMessage? hit = StateMachineEvents.GetControllerMessage<DamageMessage>(@event);
        if (hit != null)
        {
            foreach (EncounterObject? ship in Ships)
            {
                if (ship.Object == hit.Object)
                {
                    if (((EncounterShip)ship).Role == Role)
                    {
                        float health = 0.0f;
                        float maxHealth = 0.0f;
                        SpaceObjects.GetHealth(ship.Object, ref health, ref maxHealth);
                        if (FloatToInt(hit.RelativeDamage * -100.0f) - FloatToInt(health / maxHealth * -100.0f) <
                            Percent)
                        {
                            Ship = ship.Object;
                            SetState(TriggerState.TriggerFire);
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
        foreach (EncounterObject? ship in Ships)
        {
            if (ship.Hostile && ship.State == EncounterObjectState.Alive && ((EncounterShip)ship).Role == Role)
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
