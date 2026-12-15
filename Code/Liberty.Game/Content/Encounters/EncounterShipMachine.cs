using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterShipMachine : EncounterObjectMachine
{
    public EncounterShipMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? Find(ObjectId objectId)
    {
        return Ships.Find(objectId);
    }

    public EncounterObject Get(ObjectId objectId) => Ships.Require(objectId);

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

    public override bool HandleEvent(StateMachineEvent @event, int state)
    {
        if (state != 0)
        {
            return false;
        }

        ObjectDestroyedMessage? destroyedMessage =
            StateMachineEvents.GetControllerMessage<ObjectDestroyedMessage>(@event);
        if (destroyedMessage != null)
        {
            EncounterShip? ship = (EncounterShip?)Find(destroyedMessage.Object);
            if (ship != null)
            {
                ship.State = EncounterObjectState.Destroyed;

                EncounterShipDestroyedMessage destroyed = new() { Object = ship.Object };
                SendImmediateMessage(destroyed, Owner);

                EncounterObjectList group = FindGroup(ship.GroupId);
                uint destroyedCount = 0;
                bool targetsLeft = false;
                foreach (EncounterObject? other in group)
                {
                    if (other.State == EncounterObjectState.Destroyed)
                    {
                        destroyedCount++;
                    }
                    if (other.State == EncounterObjectState.Alive && other.IsTarget)
                    {
                        targetsLeft = true;
                    }
                }
                if (destroyedCount == (uint)group.Count)
                {
                    EncounterShipGroupDestroyedMessage groupDestroyed = new() { Object = ship.Object };
                    SendImmediateMessage(groupDestroyed, Owner);
                }
                if (ship.IsTarget && !targetsLeft)
                {
                    EncounterShipLastDestroyedMessage last = new() { Object = ship.Object };
                    SendImmediateMessage(last, Owner);
                }
            }
            return true;
        }
        return false;
    }

    public EncounterObjectList Find(EncounterShipRole? role, EncounterObjectState state, bool targetsOnly = false)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? ship in Ships)
        {
            if ((role == null || ((EncounterShip)ship).Role == role) && ship.State == state &&
                (!targetsOnly || ship.IsTarget))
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
                if (((EncounterShip)ship).GroupId == group)
                {
                    result.Add(ship);
                }
            }
        }
        return result;
    }
}
