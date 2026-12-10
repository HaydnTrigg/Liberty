
namespace Liberty.Game.Content;
using static Liberty.Game.Content.CombatSequence_cpp;

public partial class GcsCombatSequence
{
    public GcsCombatSequence(GcsCombatEvent? @event)
    {
        system = @event.system;

        switch (@event.get_type())
        {
            case 6:
            {
                uint target_type = 0, ship_type = 0;
                if (Pub.SpaceObj.GetType(@event.receiver, ref target_type) != 0)
                {
                    target_type = 0;
                }
                if (Pub.SpaceObj.GetType(@event.sender, ref ship_type) != 0)
                {
                    ship_type = 0;
                }

                if ((target_type & OBJ_SHIPS) == 0)
                {
                    return;
                }

                if ((ship_type & OBJ_SHIPS) != 0)
                {
                    if (RandomIndex(2) != 0)
                    {
                        AddSequenceLine(this, ref system, new GcsCombatInflictingDamage(system, @event.sender, 0, @event.health));
                    }
                    else
                    {
                        AddSequenceLine(this, ref system, new GcsCombatTakingDamage(system, @event.receiver, 0, @event.health));
                    }
                }
                else if ((ship_type & OBJ_SOLARS) != 0)
                {
                    AddSequenceLine(this, ref system, new GcsCombatTakingDamage(system, @event.receiver, 0, @event.health));
                }
            }
            break;

            case 7:
            {
                NpcDirectives? killer = system.find_ship(@event.sender);
                NpcDirectives? victim = system.find_ship(@event.receiver);

                int choice = -1;
                if (victim != null)
                {
                    choice = killer != null ? RandomIndex(2) : 0;
                }
                else if (killer != null)
                {
                    choice = 1;
                }

                if (choice == 1)
                {
                    AddSequenceLine(this, ref system, new GcsCombatBrag(system, @event.sender, 0));
                }
                else if (choice == 0)
                {
                    GcsLine line;
                    if (RandomIndex(2) != 0)
                    {
                        line = new GcsCombatScream(system, @event.receiver, 0);
                    }
                    else
                    {
                        NpcDirectives? leader = victim.get_leader();
                        if (leader.get_id() != @event.receiver)
                        {
                            line = new GcsCombatDeathSympathy(system, leader.get_id(), @event.receiver);
                        }
                        else
                        {
                            line = new GcsCombatScream(system, @event.receiver, 0);
                        }
                    }
                    AddSequenceLine(this, ref system, line);
                }
                else
                {
                    system = null;
                }
            }
            break;

            case 8:
            {
                NpcShip? ship = system.find_npc_ship(@event.sender);
                NpcShip? other = system.find_npc_ship(@event.receiver);

                GcsLine line;
                if (ship == null)
                {
                    line = new GcsCombatInsights(system, @event.receiver, 0);
                }
                else if (other == null || RandomIndex(2) != 0)
                {
                    line = new GcsCombatHasInsights(system, @event.sender, 0);
                }
                else
                {
                    line = new GcsCombatInsights(system, @event.receiver, 0);
                }
                AddSequenceLine(this, ref system, line);
            }
            break;

            case 9:
            {
                NpcShip? npc = system.find_npc_ship(@event.sender);
                if (npc == null)
                {
                    if (GetDestinationLine(@event.sender).Length != 0)
                    {
                        AddSequenceLine(this, ref system, new GcsStationEngage(system, @event.sender, 0));
                    }
                    else
                    {
                        system = null;
                    }
                    return;
                }

                if (!InGroup(npc))
                {
                    return;
                }

                if (IsFollower(npc))
                {
                    if (!IsTalker(npc.get_leader()))
                    {
                        AddSequenceLine(this, ref system, new GcsCombatEngaging(system, npc.get_id(), @event.receiver));
                    }
                    return;
                }

                if (!IsTalker(npc))
                {
                    AddSequenceLine(this, ref system, new GcsCombatEngaging(system, npc.get_id(), @event.receiver));
                    return;
                }

                if (AddEnemySighted(this, ref system, npc) &&
                    AddSequenceLine(this, ref system, new GcsCombatEngage(system, npc.get_id(), 0)) && RandomIndex(2) != 0)
                {
                    AddAcknowledgements(this, ref system, npc);
                }
            }
            break;

            case 11:
            {
                NpcShip? npc = system.find_npc_ship(@event.sender);
                if (npc == null || !InGroup(npc))
                {
                    return;
                }

                if (IsFollower(npc) ? IsTalker(npc.get_leader()) : false)
                {
                    return;
                }

                if (!IsFollower(npc) && IsTalker(npc))
                {
                    if (AddEnemySighted(this, ref system, npc) &&
                        AddSequenceLine(this, ref system, new GcsCombatNoEngage(system, npc.get_id(), 0, @event.detail)) &&
                        RandomIndex(2) != 0)
                    {
                        AddAcknowledgements(this, ref system, npc);
                    }
                    return;
                }

                if (AddSequenceLine(this, ref system, new GcsCombatEnemySighted(system, npc.get_id(), 0)))
                {
                    AddSequenceLine(this, ref system, new GcsCombatNoEngaging(system, npc.get_id(), 0, @event.detail));
                }
            }
            break;

            case 10:
            {
                NpcShip? npc = system.find_npc_ship(@event.sender);
                if (npc == null)
                {
                    if (GetDestinationLine(@event.sender).Length != 0)
                    {
                        AddSequenceLine(this, ref system, new GcsStationAllClear(system, @event.sender, 0));
                    }
                    else
                    {
                        system = null;
                    }
                    return;
                }

                if (!InGroup(npc))
                {
                    AddSequenceLine(this, ref system, new GcsCombatAllClear(system, npc.get_id(), 0));
                    return;
                }

                if (IsFollower(npc))
                {
                    if (IsTalker(npc.get_leader()))
                    {
                        return;
                    }
                    if (@event.detail == 3)
                    {
                        AddSequenceLine(this, ref system, new GcsCombatRejoiningForm(system, npc.get_id(), 0));
                    }
                    else
                    {
                        AddSequenceLine(this, ref system, new GcsCombatAllClear(system, npc.get_id(), 0));
                    }
                    return;
                }

                if (!npc.is_space_pop() || !IsTalker(npc))
                {
                    AddSequenceLine(this, ref system, new GcsCombatAllClear(system, npc.get_id(), 0));
                    return;
                }

                if (!AddSequenceLine(this, ref system, new GcsCombatDisengage(system, npc.get_id(), 0)))
                {
                    return;
                }

                switch (npc.get_behavior_type())
                {
                    case MB_TRADE:
                        if (!AddSequenceLine(this, ref system, new GcsCombatResumeTrade(system, npc.get_id(), 0)))
                        {
                            return;
                        }
                        break;

                    case MB_PATROL_PATH:
                    case MB_WANDER:
                        if (!AddSequenceLine(this, ref system, new GcsCombatResumePatrol(system, npc.get_id(), 0)))
                        {
                            return;
                        }
                        break;
                }

                if (RandomIndex(2) != 0)
                {
                    AddAcknowledgements(this, ref system, npc);
                }
            }
            break;

            case 12:
            {
                NpcShip? npc = system.find_npc_ship(@event.sender);
                if (npc == null || !npc.is_npc_ship() || IsFollower(npc))
                {
                    return;
                }

                NpcShip? other = system.find_npc_ship(@event.receiver);
                if (other == null || !other.is_npc_ship())
                {
                    return;
                }

                if (RandomIndex(2) != 0)
                {
                    AddSequenceLine(this, ref system, new GcsCombatOfferHelp(system, @event.sender, @event.receiver));
                }
                else if (AddSequenceLine(this, ref system, new GcsCombatAskForHelp(system, @event.receiver, @event.sender)))
                {
                    AddSequenceLine(this, ref system, new GcsCombatComingIn(system, @event.sender, @event.receiver));
                }
            }
            break;

            case 13:
                AddSequenceLine(this, ref system, new GcsCombatDrift(system, @event.sender, 0));
                break;

            case 16:
                AddSequenceLine(this, ref system, new GcsCombatTakingLead(system, @event.sender, 0));
                break;

            case 14:
            {
                NpcShip? npc = system.find_npc_ship(@event.sender);
                if (npc == null)
                {
                    system = null;
                    return;
                }

                if (InGroup(npc))
                {
                    if (IsFollower(npc))
                    {
                        if (IsTalker(npc.get_leader()))
                        {
                            return;
                        }
                    }
                    else if (npc.is_space_pop() && IsTalker(npc))
                    {
                        if (AddSequenceLine(this, ref system, new GcsCombatRetreat(system, npc.get_id(), 0, @event.detail)) &&
                            RandomIndex(2) != 0)
                        {
                            AddAcknowledgements(this, ref system, npc);
                        }
                        return;
                    }
                }
                AddSequenceLine(this, ref system, new GcsCombatFlee(system, npc.get_id(), 0, @event.detail));
            }
            break;

            case 15:
                if (system.find_npc_ship(@event.receiver) != null)
                {
                    AddSequenceLine(this, ref system, new GcsCombatFriendlyFire(system, @event.receiver, @event.sender));
                }
                break;
        }
    }
}

internal static partial class CombatSequence_cpp
{
    internal static NpcDirectives? FindFreeWingman(NpcShip? npc)
    {
        StdVector<NpcDirectives?> group = new();
        CollectFollowers(group, npc.get_leader_id());

        for (StdVector<NpcDirectives?>.Iterator it = group.begin() + 1; it != group.end(); ++it)
        {
            if (FindPlayerByShip(it.Value.get_id()) == null)
            {
                return it.Value;
            }
        }
        return null;
    }

    internal static void AddAcknowledgements(GcsSequence sequence, ref SystemInfo? system, NpcShip? npc)
    {
        StdVector<NpcDirectives?> group = new();
        CollectFollowers(group, npc.get_leader_id());

        for (StdVector<NpcDirectives?>.Iterator it = group.begin() + 1; it != group.end(); ++it)
        {
            if (FindPlayerByShip(it.Value.get_id()) == null &&
                !AddSequenceLine(sequence, ref system, new GcsAcknowledge(system, it.Value.get_id(), npc.get_id())))
            {
                return;
            }
        }
    }

    internal static bool AddEnemySighted(GcsSequence sequence, ref SystemInfo? system, NpcShip? npc)
    {
        if (RandomIndex(2) != 0)
        {
            NpcDirectives? wingman = FindFreeWingman(npc);
            if (wingman != null)
            {
                return AddSequenceLine(sequence, ref system, new GcsCombatAskEngage(system, wingman.get_id(), 0));
            }
        }
        return AddSequenceLine(sequence, ref system, new GcsCombatEnemySighted(system, npc.get_id(), 0));
    }
}
