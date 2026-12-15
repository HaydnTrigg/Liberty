using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsPlayerHailSequence : GcsSequence
{
    public override bool IsValid()
    {
        return System != null;
    }

    public SystemInfo? System;

    public ContentPlayer Player;

    public NpcShip Npc;

    public GcsPlayerHailSequence(GcsPlayerHailEvent @event)
    {
        SystemInfo system = @event.RequiredSystem;
        System = system;
        Player = @event.Player;
        Npc = @event.Npc;

        Lines.EnsureCapacity(2);

        NpcShip speaker = Npc;
        if (Npc.Leader != -1)
        {
            NpcDirectives? leader = NpcGroups.FindGroupLeader(Npc.Leader);
            if (leader != null && ContentPlayer.FindByShip(leader.GetId()) == null)
            {
                speaker = (NpcShip)leader;
            }
        }

        float attitude = 0;
        Reputations.GetAttitude(speaker.RequiredReputation.GetReputation(), Player.GetReputation(), ref attitude);
        if (!(attitude >= ReputationScale.Hostile) || !speaker.IsSpacePop())
        {
            return;
        }

        ObjectId ship = Player.RequiredShip.GetId();
        if (speaker.IsInCombat())
        {
            GcsSequence.AddSequenceLine(this, ref System, new GcsHailCombatBlowoff(system, speaker.GetId(), ship));
            return;
        }

        if (Player == speaker.GetHailedBy() &&
            GameSupport.GetTimeDifference(speaker.GetHailTime(), GameSupport.GetGameTime()) < GcsSequence.HailRepeatTime)
        {
            speaker.SetHailedBy(Player);
            GcsSequence.AddSequenceLine(this, ref System, new GcsHailBlowoff(system, speaker.GetId(), ship));
            return;
        }

        speaker.SetHailedBy(Player);
        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsThisIs(system, speaker.GetId(), Player.GetShipId())))
        {
            return;
        }

        switch (speaker.GetBehaviorType())
        {
            case MetaBehaviorType.Trade:
                if (GcsSequence.AddSequenceLine(this, ref System, new GcsTradeHome(system, speaker.GetId(), ship)))
                {
                    GcsLine cargo = new GcsTradeCargo(system, speaker.GetId(), ship);
                    if (cargo.CanSend())
                    {
                        Lines.Add(cargo);
                    }
                    else
                    {
                        cargo.Delete();
                        GcsSequence.AddSequenceLine(this, ref System, new GcsGoingTo(system, speaker.GetId(), ship));
                    }
                }
                break;

            case MetaBehaviorType.PatrolPath:
                if (GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolHome(system, speaker.GetId(), ship)) &&
                    GcsSequence.AddSequenceLine(this, ref System, new GcsGoingTo(system, speaker.GetId(), ship)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolWaypoints(system, speaker.GetId(), ship));
                }
                break;

            case MetaBehaviorType.Wander:
                GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolHome(system, speaker.GetId(), ship));
                break;
        }
    }
}
