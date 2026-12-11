
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.Manager_cpp;

public partial class GcsManager
{
    public virtual void add_record(uint system, uint sender, uint receiver, uint line, float time)
    {
        records.Add(new GcsCommRecord(system, sender, receiver, line, time));
    }

    public void add_sequence(GcsCopyableSequence? sequence)
    {
        StartSequence(sequences, sequence.clone());
    }

    public void comm_done(CommCompleteMessage done)
    {
        for (int index = 0; index < sequences.Count; index++)
        {
            GcsSequence sequence = sequences[index]!;
            if (sequence.comm_done(done))
            {
                if (sequence.is_done())
                {
                    sequence.Delete();
                    sequences.Remove(sequence);
                }
                return;
            }
        }
    }

    public void update(float delta)
    {
        if (Pub.SinglePlayer())
        {
            return;
        }

        List<CommCompleteMessage> ended = new();
        for (int index = 0; index < records.Count;)
        {
            GcsCommRecord record = records[index];
            record.elapsed += delta;
            if (record.elapsed >= record.time)
            {
                CommCompleteMessage done = new();
                done.receiver = record.receiver;
                done.sender = record.sender;
                done.line = record.line;
                done.system = record.system;
                ended.Add(done);
                records.RemoveAt(index);
            }
            else
            {
                ++index;
            }
        }

        foreach (CommCompleteMessage done in ended)
        {
            Pub.Controller._SendMessage(ContentModule.Current.g_space_support_id, (int)CONTROLLER_MSG_COMM_COMPLETE, done);
        }
    }

    public float handle(GcsEvent? @event)
    {
        int kind = @event.get_type();
        switch (kind)
        {
            case 1:
            case 2:
            case 3:
            {
                GcsCommEvent comm = (GcsCommEvent)@event;
                if (!CanSendGcsLine(kind, comm.system, comm.sender, comm.receiver))
                {
                    return 0.0f;
                }
                AddGcsHistory(kind, comm.sender, kind == 2 ? comm.receiver : 0);

                GcsSequence sequence;
                if (kind == 1)
                {
                    sequence = new GcsDockHailSequence(comm);
                }
                else if (kind == 2)
                {
                    sequence = new GcsDockSequence((GcsDockEvent)@event);
                }
                else
                {
                    sequence = new GcsLaunchSequence((GcsLaunchEvent)@event);
                }
                return StartSequence(sequences, sequence) ? 1.0f : 0.0f;
            }

            case 5:
                return StartSequence(sequences, new GcsPlayerHailSequence((GcsPlayerHailEvent)@event)) ? 1.0f : 0.0f;

            case 6:
            case 8:
            case 9:
            case 10:
            case 11:
            case 12:
            case 13:
            case 14:
            case 15:
            case 16:
                return StartSequence(sequences, new GcsCombatSequence((GcsCombatEvent)@event)) ? 1.0f : 0.0f;

            case 7:
                if (StartSequence(sequences, new GcsCombatSequence((GcsCombatEvent)@event)))
                {
                    return sequences[^1].lines[0].get_length();
                }
                return 0.0f;

            case 17:
            case 18:
            case 19:
            case 20:
            case 21:
            case 22:
            case 23:
            case 24:
                return StartSequence(sequences, new GcsScanSequence((GcsScanEvent)@event)) ? 1.0f : 0.0f;

            case 25:
                return StartSequence(sequences, new GcsTalkSequence((GcsChatterEvent)@event)) ? 1.0f : 0.0f;
        }
        return 0.0f;
    }
}

internal static partial class Manager_cpp
{
    internal static bool StartSequence(List<GcsSequence?> sequences, GcsSequence? sequence)
    {
        if (!sequence.is_valid() || sequence.lines.Count == 0)
        {
            sequence.Delete();
            return false;
        }

        sequence.start();
        sequences.Add(sequence);
        return true;
    }
}
