using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterSolarMachine : EncounterObjectMachine
{
    public EncounterSolarMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? Find(ObjectId objectId)
    {
        return Solars.Find(objectId);
    }

    public EncounterObject Get(ObjectId objectId) => Solars.Require(objectId);

    public void Add(EncounterSolar record)
    {
        Solars.Add(record.Clone());
    }

    public EncounterObjectList Solars = new();

    protected override void Destruct()
    {
        Solars.DeleteAll();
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
            EncounterObject? solar = Find(destroyedMessage.Object);
            if (solar != null)
            {
                solar.State = EncounterObjectState.Destroyed;

                EncounterSolarDestroyedMessage destroyed = new() { Object = solar.Object };
                SendImmediateMessage(destroyed, Owner);
            }
            return true;
        }
        return false;
    }

    public EncounterObjectList Find(SolarKind kind, EncounterObjectState state, bool targetsOnly = false)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? solar in Solars)
        {
            if ((kind == SolarKind.None || ((EncounterSolar)solar).Kind == kind) && solar.State == state &&
                (!targetsOnly || solar.IsTarget))
            {
                result.Add(solar);
            }
        }
        return result;
    }
}
