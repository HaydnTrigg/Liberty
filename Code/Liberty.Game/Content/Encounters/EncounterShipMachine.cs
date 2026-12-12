using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterShipMachine : EncounterObjectMachine
{
    public EncounterShipMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? Find(uint objectId)
    {
        return Ships.Find(objectId);
    }

    public void Add(EncounterShip record)
    {
        Ships.Add(record.Clone());
    }

    public EncounterObjectList Ships = new();

    protected override void Destruct()
    {
        Ships.DeleteAll();
        base.Destruct();
    }

    public override bool HandleEvent(StateMachineEvent? @event, int state)
    {
        if (state != 0)
        {
            return false;
        }

        ObjectDestroyedMessage? destroyedMessage =
            (ObjectDestroyedMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.ObjectDestroyed);
        if (destroyedMessage != null)
        {
            EncounterShip? ship = (EncounterShip?)Find(destroyedMessage.Object);
            if (ship != null)
            {
                ship.State = EncounterObjectState.Destroyed;

                ShipStateMessage destroyed = new(EncounterMessageId.ShipDestroyed, ship.Object);
                SendImmediateMessage(destroyed, Owner);

                EncounterObjectList group = FindGroup(ship.GroupId);
                uint destroyedCount = 0;
                bool targetsLeft = false;
                foreach (EncounterObject? other in group)
                {
                    if (other!.State == EncounterObjectState.Destroyed)
                    {
                        destroyedCount++;
                    }
                    if (other.State == EncounterObjectState.Alive && other.Flags.HasFlag(EncounterObjectFlags.Target))
                    {
                        targetsLeft = true;
                    }
                }
                if (destroyedCount == (uint)group.Count)
                {
                    ShipStateMessage groupDestroyed = new(EncounterMessageId.ShipGroupDestroyed, ship.Object);
                    SendImmediateMessage(groupDestroyed, Owner);
                }
                if (ship.Flags.HasFlag(EncounterObjectFlags.Target) && !targetsLeft)
                {
                    ShipStateMessage last = new(EncounterMessageId.ShipLastDestroyed, ship.Object);
                    SendImmediateMessage(last, Owner);
                }
            }
            return true;
        }
        return false;
    }

    public EncounterObjectList Find(int role, int state, EncounterObjectFlags flags)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? ship in Ships)
        {
            if ((role == 0 || ((EncounterShip)ship!).Role == role) && (state == 0 || ship!.State == state) &&
                (flags == EncounterObjectFlags.None || (ship!.Flags & flags) != 0))
            {
                result.Add(ship);
            }
        }
        return result;
    }

    public EncounterObjectList FindGroup(int group)
    {
        EncounterObjectList result = new();
        if (group != -1)
        {
            foreach (EncounterObject? ship in Ships)
            {
                if (((EncounterShip)ship!).GroupId == group)
                {
                    result.Add(ship);
                }
            }
        }
        return result;
    }
}
