using System.Collections.Generic;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsTalkSequence : GcsSequence
{
    public override bool IsValid()
    {
        return System != null;
    }

    public SystemInfo? System;

    public NpcShip Npc;

    public GcsChatterTopic Topic;

    public GcsTalkSequence(GcsChatterEvent @event)
    {
        SystemInfo system = @event.RequiredSystem;
        System = system;
        Npc = @event.Npc;
        Topic = @event.Topic;

        Lines.EnsureCapacity(1);

        MetaBehaviorType type = Npc.GetBehaviorType();
        if (type == MetaBehaviorType.Trade)
        {
            switch (Topic)
            {
                case GcsChatterTopic.SmallTalk:
                {
                    GoodId good = ((TradeBehavior)Npc.Behavior.Required).GetGood();
                    if (good != GoodId.None && GameRandom.Index(2) == 0)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsTalkCargo(system, Npc.GetId(), ObjectId.None, good));
                    }
                    else
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsTradeSimple(system, Npc.GetId(), ObjectId.None));
                    }
                }
                break;

                case GcsChatterTopic.WingStatus:
                {
                    List<NpcDirectives> wing = NpcGroups.CollectWing(Npc.Leader);
                    if (wing.Count > 1)
                    {
                        GcsSequence.AddStatusLines(this, system, ref System, Npc, wing);
                    }
                    else
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsTradeSimple(system, Npc.GetId(), ObjectId.None));
                    }
                }
                break;

                case GcsChatterTopic.Rumor:
                    GcsSequence.AddSequenceLine(this, ref System, new GcsTradeRumor(system, Npc.GetId(), ObjectId.None));
                    break;
            }
        }
        else if (type == MetaBehaviorType.PatrolPath || type == MetaBehaviorType.Wander)
        {
            switch (Topic)
            {
                case GcsChatterTopic.SmallTalk:
                    GcsSequence.AddSequenceLine(this, ref System, new GcsFidgetPatrol(system, Npc.GetId(), ObjectId.None));
                    break;

                case GcsChatterTopic.WingStatus:
                {
                    List<NpcDirectives> wing = NpcGroups.CollectWing(Npc.Leader);
                    if (wing.Count <= 1)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsFidgetPatrol(system, Npc.GetId(), ObjectId.None));
                    }
                    else if (type == MetaBehaviorType.Wander || GameRandom.Index(2) != 0)
                    {
                        GcsSequence.AddStatusLines(this, system, ref System, Npc, wing);
                    }
                    else if (GcsSequence.AddSequenceLine(this, ref System, new GcsWaypointQuery(system, wing[1].GetId(), Npc.GetId())))
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsWaypointAnswer(system, Npc.GetId(), wing[1].GetId()));
                    }
                }
                break;

                case GcsChatterTopic.Rumor:
                    GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolRumor(system, Npc.GetId(), ObjectId.None));
                    break;
            }
        }
    }
}
