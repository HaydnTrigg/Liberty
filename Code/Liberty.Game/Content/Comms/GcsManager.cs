using System.Collections.Generic;

namespace Liberty.Game.Content.Comms;

public class GcsManager
{
    public List<GcsSequence?> Sequences = new();

    public List<GcsCommRecord> Records = new();

    public virtual void AddRecord(uint system, uint sender, uint receiver, uint line, float duration)
    {
        Records.Add(new GcsCommRecord(system, sender, receiver, line, duration));
    }

    public void AddSequence(GcsCopyableSequence? sequence)
    {
        StartSequence(Sequences, sequence.CloneSequence());
    }

    public void CommDone(CommCompleteMessage done)
    {
        for (int index = 0; index < Sequences.Count; index++)
        {
            GcsSequence sequence = Sequences[index]!;
            if (sequence.CommDone(done))
            {
                if (sequence.IsDone())
                {
                    sequence.Delete();
                    Sequences.Remove(sequence);
                }
                return;
            }
        }
    }

    public void Update(float delta)
    {
        if (GameApi.SinglePlayer())
        {
            return;
        }

        List<CommCompleteMessage> ended = new();
        for (int index = 0; index < Records.Count;)
        {
            GcsCommRecord record = Records[index];
            record.Elapsed += delta;
            if (record.Elapsed >= record.Duration)
            {
                CommCompleteMessage done = new();
                done.Receiver = record.Receiver;
                done.Sender = record.Sender;
                done.Line = record.Line;
                done.System = record.System;
                ended.Add(done);
                Records.RemoveAt(index);
            }
            else
            {
                ++index;
            }
        }

        foreach (CommCompleteMessage done in ended)
        {
            Controllers.SendMessage(ContentModule.Current._spaceSupportId, (int)ControllerMessage.CommComplete, done);
        }
    }

    public float Handle(GcsEvent? @event)
    {
        int kind = @event.GetEventType();
        switch (kind)
        {
            case 1:
            case 2:
            case 3:
            {
                GcsCommEvent comm = (GcsCommEvent)@event;
                if (!GcsSettings.CanSendLine(kind, comm.System, comm.Sender, comm.Receiver))
                {
                    return 0.0f;
                }
                GcsSettings.AddHistory(kind, comm.Sender, kind == 2 ? comm.Receiver : 0);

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
                return StartSequence(Sequences, sequence) ? 1.0f : 0.0f;
            }

            case 5:
                return StartSequence(Sequences, new GcsPlayerHailSequence((GcsPlayerHailEvent)@event)) ? 1.0f : 0.0f;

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
                return StartSequence(Sequences, new GcsCombatSequence((GcsCombatEvent)@event)) ? 1.0f : 0.0f;

            case 7:
                if (StartSequence(Sequences, new GcsCombatSequence((GcsCombatEvent)@event)))
                {
                    return Sequences[^1].Lines[0].GetLength();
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
                return StartSequence(Sequences, new GcsScanSequence((GcsScanEvent)@event)) ? 1.0f : 0.0f;

            case 25:
                return StartSequence(Sequences, new GcsTalkSequence((GcsChatterEvent)@event)) ? 1.0f : 0.0f;
        }
        return 0.0f;
    }

    internal static bool StartSequence(List<GcsSequence?> sequences, GcsSequence? sequence)
    {
        if (!sequence.IsValid() || sequence.Lines.Count == 0)
        {
            sequence.Delete();
            return false;
        }

        sequence.Start();
        sequences.Add(sequence);
        return true;
    }
}
