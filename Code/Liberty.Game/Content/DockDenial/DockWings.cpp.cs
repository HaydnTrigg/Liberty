
namespace Liberty.Game.Content;
using System.Collections.Generic;

public static partial class Globals
{
    public static void DockFollowers(uint system, uint ship, bool wait, bool players)
    {
        SystemInfo? info = GetSystemInfo(system);
        NpcDirectives? leader = info.find_ship(ship);
        if (leader == null || IsFollower(leader))
        {
            return;
        }

        List<NpcDirectives?> wing = CollectFollowers(leader.leader);
        if (wing.Count <= 1)
        {
            return;
        }

        List<NpcShip?> npcs = new();
        List<NpcDirectives?> ships = new();
        for (int index = 1; index < wing.Count; index++)
        {
            NpcShip? npc = info.find_npc_ship(wing[index].get_id());
            if (npc != null)
            {
                npcs.Add(npc);
            }
            else
            {
                MPlayer? player = FindPlayerByShip(wing[index].get_id());
                if (player != null && player.get_ship() != null)
                {
                    ships.Add(player.get_ship());
                }
            }
        }

        foreach (NpcShip? npc in npcs)
        {
            BreakFormation(npc);
            npc.copy_directives(leader);

            MetaBehavior? behavior = leader.is_npc_ship() ? ((NpcShip)leader).get_behavior() : null;
            if (behavior != null)
            {
                npc.set_behavior(behavior.clone(), true, false);
                ((RefCounted)npc.get_behavior()).Release();
            }
        }

        if (!players && !wait)
        {
            return;
        }

        foreach (NpcDirectives? player_ship in ships)
        {
            BreakFormation(player_ship);
        }

        if (!wait)
        {
            return;
        }

        foreach (NpcDirectives? player_ship in ships)
        {
            DirectiveList directives = leader.get_directives();
            uint target = 0;
            uint index = 0;
            if (directives.Count != 0)
            {
                NpcDirective? first = directives[0];
                if (first.get_type() == NPC_DIRECTIVE_DOCK)
                {
                    Pub.AI.DirectiveDockOp dock = ((NpcDockDirective)first).op.Clone();
                    if (FindDockReservation(player_ship.get_id(), ref dock.target, ref index))
                    {
                        dock.useIndex = true;
                        dock.index = (int)index;
                    }
                    Pub.AI.SubmitDirective(player_ship.get_id(), dock);
                }
            }
            else if (FindDockReservation(player_ship.get_id(), ref target, ref index))
            {
                Pub.AI.DirectiveDockOp dock = new();
                dock.target = target;
                dock.fireWeapons = 1;
                dock.useIndex = true;
                dock.index = (int)index;
                Pub.AI.SubmitDirective(player_ship.get_id(), dock);
            }
        }
    }

    public static void DockFollowersAtOnce(uint system, uint ship, uint target, int index)
    {
        NpcDirectives? npc = GetSystemInfo(system).find_ship(ship);
        if (npc == null)
        {
            return;
        }

        List<NpcDirectives?> wing = CollectFollowers(npc.leader);
        if (wing.Count == 0)
        {
            return;
        }

        for (int member_index = 1; member_index < wing.Count; member_index++)
        {
            DockReservation reservation = new();
            reservation.system = system;
            reservation.scripted = false;
            reservation.ship = wing[member_index].get_id();
            reservation.index = index;
            reservation.target = target;
            reservation.at_point = false;
            ContentModule.Current.dock_requests.AddLast(reservation);

            Pub.SpaceObj.Dock(wing[member_index].get_id(), target, index, PROCEED_DOCK);
        }
    }

    public static bool HasPlayerInGroup(SystemInfo? system, uint ship)
    {
        if (FindPlayerByShip(ship) != null)
        {
            return true;
        }

        NpcDirectives? npc = system.find_ship(ship);
        if (npc == null)
        {
            return false;
        }

        List<NpcDirectives?> wing = CollectFollowers(npc.leader);
        foreach (NpcDirectives? member in wing)
        {
            if (FindPlayerByShip(member.get_id()) != null)
            {
                return true;
            }
        }
        return false;
    }

    public static void SetShipLights(uint ship, bool on, bool group, SystemInfo? system)
    {
        Pub.SpaceObj.EQInfo info = new();
        info.type = 3;
        info.activate = on;

        if (!group)
        {
            Pub.SpaceObj.ActivateEquipment(ship, info);
            return;
        }

        NpcDirectives? npc = system.find_ship(ship);
        if (npc == null)
        {
            return;
        }

        List<NpcDirectives?> wing = CollectFollowers(npc.leader);
        if (wing.Count == 0)
        {
            wing.Add(npc);
        }
        foreach (NpcDirectives? member in wing)
        {
            Pub.SpaceObj.ActivateEquipment(member.get_id(), info);
        }
    }

    public static void FollowLeaderDock(NpcDirectives? ship)
    {
        if (!IsFollower(ship))
        {
            return;
        }

        NpcDirectives? npc = FindGroupLeader(ship.leader);
        if (npc == null)
        {
            return;
        }

        uint leader = npc.get_id();
        uint target = 0;
        uint index = 0;
        uint type = 0;
        if (FindDockReservation(leader, ref target, ref index, ref type) && (type == (uint)TERMINAL_JUMP || type == (uint)TERMINAL_AIRLOCK))
        {
            ContentModule.Current.dock_requests.AddLast(new DockReservation(ship, target, (int)index));
            Pub.SpaceObj.Dock(ship.get_id(), target, (int)index, PROCEED_DOCK);
        }
    }

    public static void CancelLeaderDock(NpcDirectives? ship, int leader)
    {
        NpcDirectives? npc = FindGroupLeader(leader);
        if (npc == null)
        {
            return;
        }

        uint id = npc.get_id();
        foreach (DockReservation reservation in ContentModule.Current.dock_requests)
        {
            if (reservation.ship == id)
            {
                Pub.SpaceObj.TerminalInfo terminal = new();
                Pub.SpaceObj.GetTerminalInfo(reservation.target, reservation.index, terminal);
                if (terminal.type == (int)TERMINAL_JUMP || terminal.type == (int)TERMINAL_AIRLOCK)
                {
                    CancelDock(ship.get_id(), false);
                }
                return;
            }
        }
    }
}
