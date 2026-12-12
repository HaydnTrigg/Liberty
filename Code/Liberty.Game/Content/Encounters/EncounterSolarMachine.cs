using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterSolarMachine : EncounterObjectMachine
{
    public EncounterSolarMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? Find(uint objectId)
    {
        return Solars.Find(objectId);
    }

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
            EncounterObject? solar = Find(destroyedMessage.Object);
            if (solar != null)
            {
                solar.State = EncounterObjectState.Destroyed;

                SolarStateMessage destroyed = new(EncounterMessageId.SolarDestroyed, solar.Object);
                SendImmediateMessage(destroyed, Owner);
            }
            return true;
        }
        return false;
    }

    public EncounterObjectList Find(int kind, int state, EncounterObjectFlags flags)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? solar in Solars)
        {
            if ((kind == -1 || ((EncounterSolar)solar!).Kind == kind) && (state == 0 || solar!.State == state) &&
                (flags == EncounterObjectFlags.None || (solar!.Flags & flags) != 0))
            {
                result.Add(solar);
            }
        }
        return result;
    }
}
