using Liberty.Game.Content.Comms;

namespace Liberty.Game.Content.Encounters;

public class EncounterCondition : GcsCopyableSequence
{
    public EncounterCondition()
    {
        Started = false;
        Delay = 0.0f;
        Event = EncounterCommEvent.None;
    }

    public bool Started;
    public float Delay;
    public EncounterCommEvent Event;

    public EncounterCondition Clone()
    {
        EncounterCondition copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterCondition other)
    {
        Lines.Clear();
        Lines.AddRange(other.Lines);
        Done = other.Done;
        Started = other.Started;
        Delay = other.Delay;
        Event = other.Event;
    }

    public override bool IsValid()
    {
        if (!Started)
        {
            return false;
        }
        foreach (GcsLine? line in Lines)
        {
            if (!line.CanSend())
            {
                return false;
            }
        }
        return true;
    }

    public override GcsCopyableSequence CloneSequence()
    {
        EncounterCondition copy = Clone();
        copy.CloneLines();
        return copy;
    }
}
