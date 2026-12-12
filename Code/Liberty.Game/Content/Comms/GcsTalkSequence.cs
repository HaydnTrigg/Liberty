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

    public NpcShip? Npc;

    public int Topic;

    public GcsTalkSequence(GcsChatterEvent? @event)
    {
        System = @event.System;
        Npc = @event.Npc;
        Topic = @event.Topic;

        Lines.EnsureCapacity(1);

        int type = Npc.GetBehaviorType();
        if (type == MetaBehaviorType.Trade)
        {
            switch (Topic)
            {
                case 0:
                {
                    uint good = ((TradeBehavior)Npc.GetBehavior()).GetGood();
                    if (good != 0 && GameRandom.Index(2) == 0)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsTalkCargo(System, Npc.GetId(), 0, good));
                    }
                    else
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsTradeSimple(System, Npc.GetId(), 0));
                    }
                }
                break;

                case 1:
                {
                    List<NpcDirectives?> wing = NpcGroups.CollectWing(Npc.Leader);
                    if (wing.Count > 1)
                    {
                        GcsSequence.AddStatusLines(this, ref System, Npc, wing);
                    }
                    else
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsTradeSimple(System, Npc.GetId(), 0));
                    }
                }
                break;

                case 2:
                    GcsSequence.AddSequenceLine(this, ref System, new GcsTradeRumor(System, Npc.GetId(), 0));
                    break;
            }
        }
        else if (type == MetaBehaviorType.PatrolPath || type == MetaBehaviorType.Wander)
        {
            switch (Topic)
            {
                case 0:
                    GcsSequence.AddSequenceLine(this, ref System, new GcsFidgetPatrol(System, Npc.GetId(), 0));
                    break;

                case 1:
                {
                    List<NpcDirectives?> wing = NpcGroups.CollectWing(Npc.Leader);
                    if (wing.Count <= 1)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsFidgetPatrol(System, Npc.GetId(), 0));
                    }
                    else if (type == MetaBehaviorType.Wander || GameRandom.Index(2) != 0)
                    {
                        GcsSequence.AddStatusLines(this, ref System, Npc, wing);
                    }
                    else if (GcsSequence.AddSequenceLine(this, ref System, new GcsWaypointQuery(System, wing[1].GetId(), Npc.GetId())))
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsWaypointAnswer(System, Npc.GetId(), wing[1].GetId()));
                    }
                }
                break;

                case 2:
                    GcsSequence.AddSequenceLine(this, ref System, new GcsPatrolRumor(System, Npc.GetId(), 0));
                    break;
            }
        }
    }
}
