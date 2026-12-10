
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Manager_cpp;

public partial class GcsManager
{
    public virtual void add_record(uint system, uint sender, uint receiver, uint line, float time)
    {
        records.push_back(new GcsCommRecord(system, sender, receiver, line, time));
    }

    public void add_sequence(GcsCopyableSequence? sequence)
    {
        StartSequence(sequences, sequence.clone());
    }

    public void comm_done(CommCompleteMessage done)
    {
        for (StdList<GcsSequence?>.Iterator it = sequences.begin(); it != sequences.end(); ++it)
        {
            if (it.Value.comm_done(done))
            {
                if (it.Value.is_done())
                {
                    it.Value.Delete();
                    sequences.erase(it);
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

        StdVector<CommCompleteMessage> ended = new();
        StdVector<GcsCommRecord>.Iterator it = records.begin();
        while (it != records.end())
        {
            it.Value.elapsed += delta;
            if (it.Value.elapsed >= it.Value.time)
            {
                CommCompleteMessage done = new();
                done.receiver = it.Value.receiver;
                done.sender = it.Value.sender;
                done.line = it.Value.line;
                done.system = it.Value.system;
                ended.push_back(done);
                it = records.erase(it);
            }
            else
            {
                ++it;
            }
        }

        foreach (CommCompleteMessage done in ended)
        {
            Pub.Controller._SendMessage(g_space_support_id, (int)CONTROLLER_MSG_COMM_COMPLETE, done);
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
                    return sequences.back().lines[0].get_length();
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
    internal static bool StartSequence(StdList<GcsSequence?> sequences, GcsSequence? sequence)
    {
        if (!sequence.is_valid() || sequence.lines.empty())
        {
            sequence.Delete();
            return false;
        }

        sequence.start();
        sequences.push_back(sequence);
        return true;
    }
}
