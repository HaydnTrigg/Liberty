using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsDockSequence : GcsSequence
{
    public SystemInfo? System;

    public uint Station;

    public uint Ship;

    public int DockIndex;

    public int DockType;

    public int Response;

    public bool Cleared;

    public GcsDockSequence(GcsDockEvent? @event)
    {
        System = @event.System;
        Station = @event.Sender;
        Ship = @event.Receiver;
        DockIndex = @event.DockIndex;
        DockType = @event.DockType;
        Response = @event.Response;
        Cleared = @event.Cleared;

        Lines.EnsureCapacity(2);

        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(Station, ref type);
        switch (type)
        {
            case ObjectType.TradelaneRing:
            {
                NpcShip? npc = System.FindNpcShip(Ship);
                if (npc != null && npc.IsSpacePop() && GcsSpeakers.InGroup(npc) && GcsSpeakers.IsFormationLeader(npc))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsTradeLaneStart(System, Ship, 0));
                }
            }
            break;

            case ObjectType.AirlockGate:
                break;

            case ObjectType.JumpGate:
            case ObjectType.JumpHole:
            {
                NpcShip? npc = System.FindNpcShip(Ship);
                if (npc == null || !npc.IsSpacePop() || !GcsSpeakers.InGroup(npc) || !GcsSpeakers.IsFormationLeader(npc))
                {
                    break;
                }

                uint destination = 0, gate = 0;
                SpaceObjects.GetJumpTarget(Station, ref destination, ref gate);
                if (Response != 4)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsJumpGateDelayed(System, Ship, 0, destination));
                }
                else if (!Cleared || GcsSequence.AddSequenceLine(this, ref System, new GcsJumpGateReady(System, Ship, 0)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsJumpGateOpen(System, Ship, 0, destination));
                }
            }
            break;

            default:
            {
                NpcShip? npc = System.FindNpcShip(Ship);
                if (Cleared)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsDockCleared(System, Station, Ship, DockType));
                    return;
                }

                if (npc != null && npc.IsSpacePop())
                {
                    if (GcsSpeakers.InGroup(npc) && GcsSpeakers.IsFormationLeader(npc) &&
                        !GcsSequence.AddSequenceLine(this, ref System, new GcsTradeLaneStop(System, Ship, 0)))
                    {
                        return;
                    }
                    if (!GcsSequence.AddSequenceLine(this, ref System, new GcsDockRequest(System, Ship, Station, DockType)))
                    {
                        return;
                    }
                }

                switch (Response)
                {
                    case 4:
                        GcsSequence.AddSequenceLine(this, ref System, new GcsDockGranted(System, Station, Ship, DockType, DockIndex));
                        break;

                    case 3:
                        GcsSequence.AddSequenceLine(this, ref System, new GcsDockStandby(System, Station, Ship));
                        break;

                    case 2:
                        GcsSequence.AddSequenceLine(this, ref System, new GcsDockDenied(System, Station, Ship, DockType));
                        break;

                    case 0:
                        GcsSequence.AddSequenceLine(this, ref System, new GcsDockHostile(System, Station, Ship));
                        break;
                }
            }
            break;
        }
    }

    public override bool IsValid()
    {
        return System != null && System.FindShip(Ship) != null && System.FindObject(Station) != null;
    }
}
