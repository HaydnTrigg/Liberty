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

    public GcsCombatSequence(GcsCombatEvent? @event)
    {
        System = @event.System;

        switch (@event.GetEventType())
        {
            case 6:
            {
                ObjectType targetType = ObjectType.None, shipType = ObjectType.None;
                if (!SpaceObjects.GetType(@event.Receiver, ref targetType))
                {
                    targetType = 0;
                }
                if (!SpaceObjects.GetType(@event.Sender, ref shipType))
                {
                    shipType = 0;
                }

                if ((targetType & ObjectType.Ships) == 0)
                {
                    return;
                }

                if ((shipType & ObjectType.Ships) != 0)
                {
                    if (GameRandom.Index(2) != 0)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatInflictingDamage(System, @event.Sender, 0, @event.Health));
                    }
                    else
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatTakingDamage(System, @event.Receiver, 0, @event.Health));
                    }
                }
                else if ((shipType & ObjectType.Solars) != 0)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatTakingDamage(System, @event.Receiver, 0, @event.Health));
                }
            }
            break;

            case 7:
            {
                NpcDirectives? killer = System.FindShip(@event.Sender);
                NpcDirectives? victim = System.FindShip(@event.Receiver);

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
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatBrag(System, @event.Sender, 0));
                }
                else if (choice == 0)
                {
                    GcsLine line;
                    if (GameRandom.Index(2) != 0)
                    {
                        line = new GcsCombatScream(System, @event.Receiver, 0);
                    }
                    else
                    {
                        NpcDirectives? leader = victim.GetLeader();
                        if (leader.GetId() != @event.Receiver)
                        {
                            line = new GcsCombatDeathSympathy(System, leader.GetId());
                        }
                        else
                        {
                            line = new GcsCombatScream(System, @event.Receiver, 0);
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

            case 8:
            {
                NpcShip? ship = System.FindNpcShip(@event.Sender);
                NpcShip? other = System.FindNpcShip(@event.Receiver);

                GcsLine line;
                if (ship == null)
                {
                    line = new GcsCombatInsights(System, @event.Receiver, 0);
                }
                else if (other == null || GameRandom.Index(2) != 0)
                {
                    line = new GcsCombatHasInsights(System, @event.Sender, 0);
                }
                else
                {
                    line = new GcsCombatInsights(System, @event.Receiver, 0);
                }
                GcsSequence.AddSequenceLine(this, ref System, line);
            }
            break;

            case 9:
            {
                NpcShip? npc = System.FindNpcShip(@event.Sender);
                if (npc == null)
                {
                    if (GcsLineParts.GetDestinationLine(@event.Sender).Length != 0)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsStationEngage(System, @event.Sender, 0));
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
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatEngaging(System, npc.GetId(), @event.Receiver));
                    }
                    return;
                }

                if (!GcsSpeakers.IsTalker(npc))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatEngaging(System, npc.GetId(), @event.Receiver));
                    return;
                }

                if (AddEnemySighted(this, ref System, npc) &&
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatEngage(System, npc.GetId(), 0)) && GameRandom.Index(2) != 0)
                {
                    AddAcknowledgements(this, ref System, npc);
                }
            }
            break;

            case 11:
            {
                NpcShip? npc = System.FindNpcShip(@event.Sender);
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
                    if (AddEnemySighted(this, ref System, npc) &&
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatNoEngage(System, npc.GetId(), 0, @event.Detail)) &&
                        GameRandom.Index(2) != 0)
                    {
                        AddAcknowledgements(this, ref System, npc);
                    }
                    return;
                }

                if (GcsSequence.AddSequenceLine(this, ref System, new GcsCombatEnemySighted(System, npc.GetId(), 0)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatNoEngaging(System, npc.GetId(), 0, @event.Detail));
                }
            }
            break;

            case 10:
            {
                NpcShip? npc = System.FindNpcShip(@event.Sender);
                if (npc == null)
                {
                    if (GcsLineParts.GetDestinationLine(@event.Sender).Length != 0)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsStationAllClear(System, @event.Sender, 0));
                    }
                    else
                    {
                        System = null;
                    }
                    return;
                }

                if (!GcsSpeakers.InGroup(npc))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatAllClear(System, npc.GetId(), 0));
                    return;
                }

                if (NpcDirectives.IsFollower(npc))
                {
                    if (GcsSpeakers.IsTalker(npc.GetLeader()))
                    {
                        return;
                    }
                    if (@event.Detail == 3)
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatRejoiningForm(System, npc.GetId(), 0));
                    }
                    else
                    {
                        GcsSequence.AddSequenceLine(this, ref System, new GcsCombatAllClear(System, npc.GetId(), 0));
                    }
                    return;
                }

                if (!npc.IsSpacePop() || !GcsSpeakers.IsTalker(npc))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatAllClear(System, npc.GetId(), 0));
                    return;
                }

                if (!GcsSequence.AddSequenceLine(this, ref System, new GcsCombatDisengage(System, npc.GetId(), 0)))
                {
                    return;
                }

                switch (npc.GetBehaviorType())
                {
                    case MetaBehaviorType.Trade:
                        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsCombatResumeTrade(System, npc.GetId(), 0)))
                        {
                            return;
                        }
                        break;

                    case MetaBehaviorType.PatrolPath:
                    case MetaBehaviorType.Wander:
                        if (!GcsSequence.AddSequenceLine(this, ref System, new GcsCombatResumePatrol(System, npc.GetId(), 0)))
                        {
                            return;
                        }
                        break;
                }

                if (GameRandom.Index(2) != 0)
                {
                    AddAcknowledgements(this, ref System, npc);
                }
            }
            break;

            case 12:
            {
                NpcShip? npc = System.FindNpcShip(@event.Sender);
                if (npc == null || !npc.IsNpcShip() || NpcDirectives.IsFollower(npc))
                {
                    return;
                }

                NpcShip? other = System.FindNpcShip(@event.Receiver);
                if (other == null || !other.IsNpcShip())
                {
                    return;
                }

                if (GameRandom.Index(2) != 0)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatOfferHelp(System, @event.Sender, @event.Receiver));
                }
                else if (GcsSequence.AddSequenceLine(this, ref System, new GcsCombatAskForHelp(System, @event.Receiver, @event.Sender)))
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatComingIn(System, @event.Sender, @event.Receiver));
                }
            }
            break;

            case 13:
                GcsSequence.AddSequenceLine(this, ref System, new GcsCombatDrift(System, @event.Sender, 0));
                break;

            case 16:
                GcsSequence.AddSequenceLine(this, ref System, new GcsCombatTakingLead(System, @event.Sender));
                break;

            case 14:
            {
                NpcShip? npc = System.FindNpcShip(@event.Sender);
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
                        if (GcsSequence.AddSequenceLine(this, ref System, new GcsCombatRetreat(System, npc.GetId(), 0, @event.Detail)) &&
                            GameRandom.Index(2) != 0)
                        {
                            AddAcknowledgements(this, ref System, npc);
                        }
                        return;
                    }
                }
                GcsSequence.AddSequenceLine(this, ref System, new GcsCombatFlee(System, npc.GetId(), 0, @event.Detail));
            }
            break;

            case 15:
                if (System.FindNpcShip(@event.Receiver) != null)
                {
                    GcsSequence.AddSequenceLine(this, ref System, new GcsCombatFriendlyFire(System, @event.Receiver, @event.Sender));
                }
                break;
        }
    }

    internal static NpcDirectives? FindFreeWingman(NpcShip? npc)
    {
        List<NpcDirectives?> group = NpcGroups.CollectFollowers(npc.GetLeaderId());

        for (int index = 1; index < group.Count; index++)
        {
            if (ContentPlayer.FindByShip(group[index].GetId()) == null)
            {
                return group[index];
            }
        }
        return null;
    }

    internal static void AddAcknowledgements(GcsSequence sequence, ref SystemInfo? system, NpcShip? npc)
    {
        List<NpcDirectives?> group = NpcGroups.CollectFollowers(npc.GetLeaderId());

        for (int index = 1; index < group.Count; index++)
        {
            if (ContentPlayer.FindByShip(group[index].GetId()) == null &&
                !GcsSequence.AddSequenceLine(sequence, ref system, new GcsAcknowledge(system, group[index].GetId(), npc.GetId())))
            {
                return;
            }
        }
    }

    internal static bool AddEnemySighted(GcsSequence sequence, ref SystemInfo? system, NpcShip? npc)
    {
        if (GameRandom.Index(2) != 0)
        {
            NpcDirectives? wingman = FindFreeWingman(npc);
            if (wingman != null)
            {
                return GcsSequence.AddSequenceLine(sequence, ref system, new GcsCombatAskEngage(system, wingman.GetId(), 0));
            }
        }
        return GcsSequence.AddSequenceLine(sequence, ref system, new GcsCombatEnemySighted(system, npc.GetId(), 0));
    }
}
