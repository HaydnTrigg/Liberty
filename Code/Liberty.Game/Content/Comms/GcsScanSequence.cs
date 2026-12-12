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

    public uint Scanner;

    public uint Target;

    public GcsScanSequence(GcsScanEvent? @event)
    {
        System = @event.System;
        Scanner = @event.Scanner;
        Target = @event.Target;

        Lines.EnsureCapacity(2);

        GcsLine? line = null;
        switch (@event.GetEventType())
        {
            case 17:
                line = new GcsScanAnnounce(System, Scanner, Target);
                break;

            case 18:
                line = new GcsScanNothingFound(System, Scanner, Target);
                break;

            case 19:
                line = new GcsScanOrderDrop(System, Scanner, Target);
                break;

            case 20:
                if (ContentPlayer.FindByShip(Target) != null)
                {
                    line = new GcsScanHappy(System, Scanner, Target);
                }
                else
                {
                    line = new GcsScanComply(System, Target, Scanner);
                    if (line.CanSend())
                    {
                        Lines.Add(line);
                        line = new GcsScanHappy(System, Scanner, Target);
                    }
                }
                break;

            case 21:
                if (ContentPlayer.FindByShip(Target) == null)
                {
                    line = new GcsScanRefuse(System, Target, Scanner);
                }
                break;

            case 22:
                line = new GcsScanAngry(System, Scanner, Target);
                break;

            case 24:
                line = new GcsScanLootDestroyed(System, Scanner, @event.LootTaker);
                break;
        }

        if (line != null)
        {
            GcsSequence.AddSequenceLine(this, ref System, line);
        }
    }
}
