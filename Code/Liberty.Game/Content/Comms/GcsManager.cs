using System.Collections.Generic;

namespace Liberty.Game.Content.Comms;

public class GcsManager
{
    public List<GcsSequence> Sequences = new();

    public List<GcsCommRecord> Records = new();

    public virtual void AddRecord(SystemId system, ObjectId sender, ObjectId receiver, uint line, float duration)
    {
        Records.Add(new GcsCommRecord(system, sender, receiver, line, duration));
    }

    public void AddSequence(GcsCopyableSequence sequence)
    {
        StartSequence(Sequences, sequence.CloneSequence());
    }

    public void CommDone(CommCompleteMessage done)
    {
        for (int index = 0; index < Sequences.Count; index++)
        {
            GcsSequence sequence = Sequences[index];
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
            Controllers.SendMessage(ContentModule.Current._spaceSupportId, done);
        }
    }

    public float Handle(GcsEvent @event)
    {
        GcsEventKind kind = @event.GetEventType();
        switch (kind)
        {
            case GcsEventKind.StationHail:
            case GcsEventKind.Docking:
            case GcsEventKind.Launch:
            {
                GcsCommEvent comm = (GcsCommEvent)@event;
                if (!GcsSettings.CanSendLine(kind, comm.System, comm.Sender, comm.Receiver))
                {
                    return 0.0f;
                }
                GcsSettings.AddHistory(kind, comm.Sender, kind == GcsEventKind.Docking ? comm.Receiver : ObjectId.None);

                GcsSequence sequence;
                if (kind == GcsEventKind.StationHail)
                {
                    sequence = new GcsDockHailSequence(comm);
                }
                else if (kind == GcsEventKind.Docking)
                {
                    sequence = new GcsDockSequence((GcsDockEvent)@event);
                }
                else
                {
                    sequence = new GcsLaunchSequence((GcsLaunchEvent)@event);
                }
                return StartSequence(Sequences, sequence) ? 1.0f : 0.0f;
            }

            case GcsEventKind.PlayerHail:
                return StartSequence(Sequences, new GcsPlayerHailSequence((GcsPlayerHailEvent)@event)) ? 1.0f : 0.0f;

            case GcsEventKind.Damage:
            case GcsEventKind.Insights:
            case GcsEventKind.Engage:
            case GcsEventKind.AllClear:
            case GcsEventKind.NoEngagement:
            case GcsEventKind.Help:
            case GcsEventKind.CombatDrift:
            case GcsEventKind.Flight:
            case GcsEventKind.FriendlyFire:
            case GcsEventKind.NewLeader:
                return StartSequence(Sequences, new GcsCombatSequence((GcsCombatEvent)@event)) ? 1.0f : 0.0f;

            case GcsEventKind.Kill:
                if (StartSequence(Sequences, new GcsCombatSequence((GcsCombatEvent)@event)))
                {
                    return Sequences[^1].Lines[0].GetLength();
                }
                return 0.0f;

            case GcsEventKind.ScanAnnounced:
            case GcsEventKind.ScanNothingFound:
            case GcsEventKind.ScanCargoFound:
            case GcsEventKind.ScanCargoDropped:
            case GcsEventKind.ScanRefused:
            case GcsEventKind.ScanAngry:
            case GcsEventKind.ScanSilent:
            case GcsEventKind.ScanCargoLost:
                return StartSequence(Sequences, new GcsScanSequence((GcsScanEvent)@event)) ? 1.0f : 0.0f;

            case GcsEventKind.Chatter:
                return StartSequence(Sequences, new GcsTalkSequence((GcsChatterEvent)@event)) ? 1.0f : 0.0f;
        }
        return 0.0f;
    }

    internal static bool StartSequence(List<GcsSequence> sequences, GcsSequence sequence)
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
