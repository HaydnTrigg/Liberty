using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsDockSequence : GcsSequence
{
    public SystemInfo? System;

    public ObjectId Station;

    public ObjectId Ship;

    public int DockIndex;

    public TerminalType DockType;

    public DockHostResponse Response;

    public bool Cleared;

    public GcsDockSequence(GcsDockEvent @event)
    {
        SystemInfo system = @event.RequiredSystem;
        System = system;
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
                NpcShip? npc = system.FindNpcShip(Ship);
                if (npc != null && npc.IsSpacePop() && GcsSpeakers.InGroup(npc) && GcsSpeakers.IsFormationLeader(npc))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsTradeLaneStart(system, Ship, ObjectId.None));
                }
            }
            break;

            case ObjectType.AirlockGate:
                break;

            case ObjectType.JumpGate:
            case ObjectType.JumpHole:
            {
                NpcShip? npc = system.FindNpcShip(Ship);
                if (npc == null || !npc.IsSpacePop() || !GcsSpeakers.InGroup(npc) || !GcsSpeakers.IsFormationLeader(npc))
                {
                    break;
                }

                SystemId destination = SystemId.None;
                ObjectId gate = ObjectId.None;
                SpaceObjects.GetJumpTarget(Station, ref destination, ref gate);
                if (Response != DockHostResponse.ProceedDock)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsJumpGateDelayed(system, Ship, ObjectId.None, destination));
                }
                else if (!Cleared || GcsSequence.AddSequenceLine(this, ref System, new GcsJumpGateReady(system, Ship, ObjectId.None)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsJumpGateOpen(system, Ship, ObjectId.None, destination));
                }
            }
            break;

            default:
            {
                NpcShip? npc = system.FindNpcShip(Ship);
                if (Cleared)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsDockCleared(system, Station, Ship, DockType));
                    return;
                }

                if (npc != null && npc.IsSpacePop())
                {
                    if (GcsSpeakers.InGroup(npc) && GcsSpeakers.IsFormationLeader(npc) &&
                        !GcsSequence.AddSequenceLine(this, ref System, new GcsTradeLaneStop(system, Ship, ObjectId.None)))
                    {
                        return;
                    }
                    if (!GcsSequence.AddSequenceLine(this, ref System, new GcsDockRequest(system, Ship, Station, DockType)))
                    {
                        return;
                    }
                }

                switch (Response)
                {
                    case DockHostResponse.ProceedDock:
                        GcsSequence.AddSequenceLine(this, ref System, new GcsDockGranted(system, Station, Ship, DockType, DockIndex));
                        break;

                    case DockHostResponse.DockInUse:
                        GcsSequence.AddSequenceLine(this, ref System, new GcsDockStandby(system, Station, Ship));
                        break;

                    case DockHostResponse.DockDenied:
                        GcsSequence.AddSequenceLine(this, ref System, new GcsDockDenied(system, Station, Ship, DockType));
                        break;

                    case DockHostResponse.Hostile:
                        GcsSequence.AddSequenceLine(this, ref System, new GcsDockHostile(system, Station, Ship));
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
