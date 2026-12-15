using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsDockHailSequence : GcsSequence
{
    public SystemInfo? System;

    public ObjectId Sender;

    public ObjectId Receiver;

    public GcsDockHailSequence(GcsCommEvent @event)
    {
        SystemInfo system = @event.RequiredSystem;
        System = system;
        Sender = @event.Sender;
        Receiver = @event.Receiver;

        Lines.EnsureCapacity(4);

        int receiverReputation = 0;
        SpaceObjects.GetReputation(Receiver, ref receiverReputation);

        ControlledObject? station = system.FindObject(Sender);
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

        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsDockHail(system, Sender, Receiver, attitude)))
        {
            return;
        }

        NpcShip? npc = system.FindNpcShip(Receiver);
        if (npc == null || !npc.IsSpacePop())
        {
            return;
        }

        if (!(attitude > ReputationScale.Hostile))
        {
            GcsSequence.AddSequenceLine(this, ref System, new GcsDockHailAngry(system, Receiver, Sender));
            return;
        }

        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsDockHailAnswer(system, Receiver, Sender)) ||
            !GcsSequence.AddSequenceLine(this, ref System, new GcsDockHailReceived(system, Sender, Receiver)))
        {
            return;
        }

        switch (npc.GetBehaviorType())
        {
            case MetaBehaviorType.Trade:
                if (GcsSequence.AddSequenceLine(this, ref System, new GcsTradeHome(system, Receiver, Sender)))
                {
                    GcsLine cargo = new GcsTradeCargo(system, Receiver, Sender);
                    if (cargo.CanSend())
                    {
                        Lines.Add(cargo);
                    }
                    else
                    {
                        cargo.Delete();
                        GcsSequence.AddSequenceLine(this, ref System, new GcsGoingTo(system, Receiver, Sender));
                    }
                }
                break;

            case MetaBehaviorType.PatrolPath:
                if (GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolHome(system, Receiver, Sender)) &&
                    GcsSequence.AddSequenceLine(this, ref System, new GcsGoingTo(system, Receiver, Sender)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolWaypoints(system, Receiver, Sender));
                }
                break;

            case MetaBehaviorType.Wander:
                if (GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolHome(system, Receiver, Sender)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsGoingTo(system, Receiver, Sender));
                }
                break;
        }
    }

    public override bool IsValid()
    {
        return System != null && System.FindShip(Receiver) != null && System.FindObject(Sender) != null;
    }
}
