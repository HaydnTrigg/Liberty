using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsDockHailSequence : GcsSequence
{
    public SystemInfo? System;

    public uint Sender;

    public uint Receiver;

    public GcsDockHailSequence(GcsCommEvent? @event)
    {
        System = @event.System;
        Sender = @event.Sender;
        Receiver = @event.Receiver;

        Lines.EnsureCapacity(4);

        int receiverReputation = 0;
        SpaceObjects.GetReputation(Receiver, ref receiverReputation);

        ControlledObject? station = System.FindObject(Sender);
        if (station == null)
        {
            System = null;
            return;
        }

        ReputationInstance? stationReputation = station.Reputation;
        if (stationReputation == null)
        {
            return;
        }

        float attitude = 0;
        Reputations.GetAttitude(stationReputation.GetReputation(), receiverReputation, ref attitude);

        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsDockHail(System, Sender, Receiver, attitude)))
        {
            return;
        }

        NpcShip? npc = System.FindNpcShip(Receiver);
        if (npc == null || !npc.IsSpacePop())
        {
            return;
        }

        if (!(attitude > ReputationScale.Hostile))
        {
            GcsSequence.AddSequenceLine(this, ref System, new GcsDockHailAngry(System, Receiver, Sender));
            return;
        }

        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsDockHailAnswer(System, Receiver, Sender)) ||
            !GcsSequence.AddSequenceLine(this, ref System, new GcsDockHailReceived(System, Sender, Receiver)))
        {
            return;
        }

        switch (npc.GetBehaviorType())
        {
            case MetaBehaviorType.Trade:
                if (GcsSequence.AddSequenceLine(this, ref System, new GcsTradeHome(System, Receiver, Sender)))
                {
                    GcsLine cargo = new GcsTradeCargo(System, Receiver, Sender);
                    if (cargo.CanSend())
                    {
                        Lines.Add(cargo);
                    }
                    else
                    {
                        cargo.Delete();
                        GcsSequence.AddSequenceLine(this, ref System, new GcsGoingTo(System, Receiver, Sender));
                    }
                }
                break;

            case MetaBehaviorType.PatrolPath:
                if (GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolHome(System, Receiver, Sender)) &&
                    GcsSequence.AddSequenceLine(this, ref System, new GcsGoingTo(System, Receiver, Sender)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolWaypoints(System, Receiver, Sender));
                }
                break;

            case MetaBehaviorType.Wander:
                if (GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolHome(System, Receiver, Sender)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsGoingTo(System, Receiver, Sender));
                }
                break;
        }
    }

    public override bool IsValid()
    {
        return System != null && System.FindShip(Receiver) != null && System.FindObject(Sender) != null;
    }
}
