using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsScanSequence : GcsSequence
{
    public override bool IsValid()
    {
        return System != null;
    }

    public SystemInfo? System;

    public ObjectId Scanner;

    public ObjectId Target;

    public GcsScanSequence(GcsScanEvent @event)
    {
        System = @event.System;
        Scanner = @event.Scanner;
        Target = @event.Target;

        Lines.EnsureCapacity(2);

        GcsLine? line = null;
        switch (@event.GetEventType())
        {
            case GcsEventKind.ScanAnnounced:
                line = new GcsScanAnnounce(@event.RequiredSystem, Scanner, Target);
                break;

            case GcsEventKind.ScanNothingFound:
                line = new GcsScanNothingFound(@event.RequiredSystem, Scanner, Target);
                break;

            case GcsEventKind.ScanCargoFound:
                line = new GcsScanOrderDrop(@event.RequiredSystem, Scanner, Target);
                break;

            case GcsEventKind.ScanCargoDropped:
                if (ContentPlayer.FindByShip(Target) != null)
                {
                    line = new GcsScanHappy(@event.RequiredSystem, Scanner, Target);
                }
                else
                {
                    line = new GcsScanComply(@event.RequiredSystem, Target, Scanner);
                    if (line.CanSend())
                    {
                        Lines.Add(line);
                        line = new GcsScanHappy(@event.RequiredSystem, Scanner, Target);
                    }
                }
                break;

            case GcsEventKind.ScanRefused:
                if (ContentPlayer.FindByShip(Target) == null)
                {
                    line = new GcsScanRefuse(@event.RequiredSystem, Target, Scanner);
                }
                break;

            case GcsEventKind.ScanAngry:
                line = new GcsScanAngry(@event.RequiredSystem, Scanner, Target);
                break;

            case GcsEventKind.ScanCargoLost:
                line = new GcsScanLootDestroyed(@event.RequiredSystem, Scanner, @event.LootTaker);
                break;
        }

        if (line != null)
        {
            GcsSequence.AddSequenceLine(this, ref System, line);
        }
    }
}
