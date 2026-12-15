using System.Collections.Generic;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public abstract class GcsSequence
{
    public GcsSequence()
    {
        Done = false;
    }

    public abstract bool IsValid();

    public virtual bool IsDone()
    {
        return Done;
    }

    public List<GcsLine> Lines = new();

    public bool Done;

    protected virtual void Destruct()
    {
        foreach (GcsLine line in Lines)
        {
            line.Delete();
        }
    }

    public void Delete() => Destruct();

    public virtual void Start()
    {
        if (Lines.Count != 0)
        {
            Lines[0].Send();
        }
    }

    public virtual bool CommDone(CommCompleteMessage comm)
    {
        for (int index = 0; index < Lines.Count; index++)
        {
            if (Lines[index].IsDone(comm))
            {
                Lines[index].Delete();
                Lines.RemoveAt(index);

                if (index < Lines.Count && Lines[index].CanSend())
                {
                    Lines[index].Send();
                }
                else
                {
                    Done = true;
                }
                return true;
            }
        }
        return false;
    }

    public static bool AddSequenceLine(GcsSequence sequence, ref SystemInfo? system, GcsLine line)
    {
        if (!line.CanSend())
        {
            line.Delete();
            system = null;
            return false;
        }

        sequence.Lines.Add(line);
        return true;
    }

    internal const double HailRepeatTime = 15.0;

    internal static void AddStatusLines(GcsSequence sequence, SystemInfo lineSystem, ref SystemInfo? system, NpcShip npc, List<NpcDirectives> wing)
    {
        if (!AddSequenceLine(sequence, ref system, new GcsAskStatus(lineSystem, npc.GetId(), ObjectId.None)))
        {
            return;
        }

        for (int index = 1; index < wing.Count; index++)
        {
            if (!AddSequenceLine(sequence, ref system, new GcsSayStatus(lineSystem, wing[index].GetId(), npc.GetId())))
            {
                return;
            }
        }
    }
}
