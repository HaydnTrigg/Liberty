using System.Collections.Generic;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsCombatSequence : GcsSequence
{
    public override bool IsValid()
    {
        return System != null;
    }

    public SystemInfo? System;

    public GcsCombatSequence(GcsCombatEvent @event)
    {
        SystemInfo system = @event.RequiredSystem;
        System = system;

        switch (@event.GetEventType())
        {
            case GcsEventKind.Damage:
            {
                ObjectType targetType = ObjectType.None, shipType = ObjectType.None;
                if (!SpaceObjects.GetType(@event.Receiver, ref targetType))
                {
                    targetType = ObjectType.None;
                }
                if (!SpaceObjects.GetType(@event.Sender, ref shipType))
                {
                    shipType = ObjectType.None;
                }

                if (!targetType.IsShip)
                {
                    return;
                }

                if (shipType.IsShip)
                {
                    if (GameRandom.Index(2) != 0)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatInflictingDamage(system, @event.Sender, ObjectId.None, @event.Health));
                    }
                    else
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatTakingDamage(system, @event.Receiver, ObjectId.None, @event.Health));
                    }
                }
                else if (shipType.IsSolar)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatTakingDamage(system, @event.Receiver, ObjectId.None, @event.Health));
                }
            }
            break;

            case GcsEventKind.Kill:
            {
                NpcDirectives? killer = system.FindShip(@event.Sender);
                NpcDirectives? victim = system.FindShip(@event.Receiver);

                int choice = -1;
                if (victim != null)
                {
                    choice = killer != null ? GameRandom.Index(2) : 0;
                }
                else if (killer != null)
                {
                    choice = 1;
                }

                if (choice == 1)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatBrag(system, @event.Sender, ObjectId.None));
                }
                else if (victim != null)
                {
                    GcsLine line;
                    if (GameRandom.Index(2) != 0)
                    {
                        line = new GcsCombatScream(system, @event.Receiver, ObjectId.None);
                    }
                    else
                    {
                        NpcDirectives leader = victim.GetLeader();
                        if (leader.GetId() != @event.Receiver)
                        {
                            line = new GcsCombatDeathSympathy(system, leader.GetId());
                        }
                        else
                        {
                            line = new GcsCombatScream(system, @event.Receiver, ObjectId.None);
                        }
                    }
                    GcsSequence.AddSequenceLine(this, ref System, line);
                }
                else
                {
                    System = null;
                }
            }
            break;

            case GcsEventKind.Insights:
            {
                NpcShip? ship = system.FindNpcShip(@event.Sender);
                NpcShip? other = system.FindNpcShip(@event.Receiver);

                GcsLine line;
                if (ship == null)
                {
                    line = new GcsCombatInsights(system, @event.Receiver, ObjectId.None);
                }
                else if (other == null || GameRandom.Index(2) != 0)
                {
                    line = new GcsCombatHasInsights(system, @event.Sender, ObjectId.None);
                }
                else
                {
                    line = new GcsCombatInsights(system, @event.Receiver, ObjectId.None);
                }
                GcsSequence.AddSequenceLine(this, ref System, line);
            }
            break;

            case GcsEventKind.Engage:
            {
                NpcShip? npc = system.FindNpcShip(@event.Sender);
                if (npc == null)
                {
                    if (GcsLineParts.GetDestinationLine(@event.Sender).Length != 0)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsStationEngage(system, @event.Sender, ObjectId.None));
                    }
                    else
                    {
                        System = null;
                    }
                    return;
                }

                if (!GcsSpeakers.InGroup(npc))
                {
                    return;
                }

                if (NpcDirectives.IsFollower(npc))
                {
                    if (!GcsSpeakers.IsTalker(npc.GetLeader()))
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatEngaging(system, npc.GetId(), @event.Receiver));
                    }
                    return;
                }

                if (!GcsSpeakers.IsTalker(npc))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatEngaging(system, npc.GetId(), @event.Receiver));
                    return;
                }

                if (AddEnemySighted(this, system, ref System, npc) &&
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatEngage(system, npc.GetId(), ObjectId.None)) && GameRandom.Index(2) != 0)
                {
                    AddAcknowledgements(this, system, ref System, npc);
                }
            }
            break;

            case GcsEventKind.NoEngagement:
            {
                NpcShip? npc = system.FindNpcShip(@event.Sender);
                if (npc == null || !GcsSpeakers.InGroup(npc))
                {
                    return;
                }

                if (NpcDirectives.IsFollower(npc) ? GcsSpeakers.IsTalker(npc.GetLeader()) : false)
                {
                    return;
                }

                if (!NpcDirectives.IsFollower(npc) && GcsSpeakers.IsTalker(npc))
                {
                    if (AddEnemySighted(this, system, ref System, npc) &&
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatNoEngage(system, npc.GetId(), ObjectId.None, @event.CombatState)) &&
                        GameRandom.Index(2) != 0)
                    {
                        AddAcknowledgements(this, system, ref System, npc);
                    }
                    return;
                }

                if (GcsSequence.AddSequenceLine(this, ref System, new GcsCombatEnemySighted(system, npc.GetId(), ObjectId.None)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatNoEngaging(system, npc.GetId(), ObjectId.None, @event.CombatState));
                }
            }
            break;

            case GcsEventKind.AllClear:
            {
                NpcShip? npc = system.FindNpcShip(@event.Sender);
                if (npc == null)
                {
                    if (GcsLineParts.GetDestinationLine(@event.Sender).Length != 0)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsStationAllClear(system, @event.Sender, ObjectId.None));
                    }
                    else
                    {
                        System = null;
                    }
                    return;
                }

                if (!GcsSpeakers.InGroup(npc))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatAllClear(system, npc.GetId(), ObjectId.None));
                    return;
                }

                if (NpcDirectives.IsFollower(npc))
                {
                    if (!GcsSpeakers.IsTalker(npc.GetLeader()))
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatAllClear(system, npc.GetId(), ObjectId.None));
                    }
                    return;
                }

                if (!npc.IsSpacePop() || !GcsSpeakers.IsTalker(npc))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatAllClear(system, npc.GetId(), ObjectId.None));
                    return;
                }

                if (!GcsSequence.AddSequenceLine(this, ref System, new GcsCombatDisengage(system, npc.GetId(), ObjectId.None)))
                {
                    return;
                }

                switch (npc.GetBehaviorType())
                {
                    case MetaBehaviorType.Trade:
                        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsCombatResumeTrade(system, npc.GetId(), ObjectId.None)))
                        {
                            return;
                        }
                        break;

                    case MetaBehaviorType.PatrolPath:
                    case MetaBehaviorType.Wander:
                        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsCombatResumePatrol(system, npc.GetId(), ObjectId.None)))
                        {
                            return;
                        }
                        break;
                }

                if (GameRandom.Index(2) != 0)
                {
                    AddAcknowledgements(this, system, ref System, npc);
                }
            }
            break;

            case GcsEventKind.Help:
            {
                NpcShip? npc = system.FindNpcShip(@event.Sender);
                if (npc == null || !npc.IsNpcShip() || NpcDirectives.IsFollower(npc))
                {
                    return;
                }

                NpcShip? other = system.FindNpcShip(@event.Receiver);
                if (other == null || !other.IsNpcShip())
                {
                    return;
                }

                if (GameRandom.Index(2) != 0)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatOfferHelp(system, @event.Sender, @event.Receiver));
                }
                else if (GcsSequence.AddSequenceLine(this, ref System, new GcsCombatAskForHelp(system, @event.Receiver, @event.Sender)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatComingIn(system, @event.Sender, @event.Receiver));
                }
            }
            break;

            case GcsEventKind.CombatDrift:
                GcsSequence.AddSequenceLine(this, ref System, new GcsCombatDrift(system, @event.Sender, ObjectId.None));
                break;

            case GcsEventKind.NewLeader:
                GcsSequence.AddSequenceLine(this, ref System, new GcsCombatTakingLead(system, @event.Sender));
                break;

            case GcsEventKind.Flight:
            {
                NpcShip? npc = system.FindNpcShip(@event.Sender);
                if (npc == null)
                {
                    System = null;
                    return;
                }

                if (GcsSpeakers.InGroup(npc))
                {
                    if (NpcDirectives.IsFollower(npc))
                    {
                        if (GcsSpeakers.IsTalker(npc.GetLeader()))
                        {
                            return;
                        }
                    }
                    else if (npc.IsSpacePop() && GcsSpeakers.IsTalker(npc))
                    {
                        if (GcsSequence.AddSequenceLine(this, ref System, new GcsCombatRetreat(system, npc.GetId(), ObjectId.None, @event.FleeReason)) &&
                            GameRandom.Index(2) != 0)
                        {
                            AddAcknowledgements(this, system, ref System, npc);
                        }
                        return;
                    }
                }
                GcsSequence.AddSequenceLine(this, ref System, new GcsCombatFlee(system, npc.GetId(), ObjectId.None, @event.FleeReason));
            }
            break;

            case GcsEventKind.FriendlyFire:
                if (system.FindNpcShip(@event.Receiver) != null)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatFriendlyFire(system, @event.Receiver, @event.Sender));
                }
                break;
        }
    }

    internal static NpcDirectives? FindFreeWingman(NpcShip npc)
    {
        List<NpcDirectives> group = NpcGroups.CollectFollowers(npc.GetLeaderId());

        for (int index = 1; index < group.Count; index++)
        {
            if (ContentPlayer.FindByShip(group[index].GetId()) == null)
            {
                return group[index];
            }
        }
        return null;
    }

    internal static void AddAcknowledgements(GcsSequence sequence, SystemInfo lineSystem, ref SystemInfo? system, NpcShip npc)
    {
        List<NpcDirectives> group = NpcGroups.CollectFollowers(npc.GetLeaderId());

        for (int index = 1; index < group.Count; index++)
        {
            if (ContentPlayer.FindByShip(group[index].GetId()) == null &&
                !GcsSequence.AddSequenceLine(sequence, ref system, new GcsAcknowledge(lineSystem, group[index].GetId(), npc.GetId())))
            {
                return;
            }
        }
    }

    internal static bool AddEnemySighted(GcsSequence sequence, SystemInfo lineSystem, ref SystemInfo? system, NpcShip npc)
    {
        if (GameRandom.Index(2) != 0)
        {
            NpcDirectives? wingman = FindFreeWingman(npc);
            if (wingman != null)
            {
                return GcsSequence.AddSequenceLine(sequence, ref system, new GcsCombatAskEngage(lineSystem, wingman.GetId(), ObjectId.None));
            }
        }
        return GcsSequence.AddSequenceLine(sequence, ref system, new GcsCombatEnemySighted(lineSystem, npc.GetId(), ObjectId.None));
    }
}
