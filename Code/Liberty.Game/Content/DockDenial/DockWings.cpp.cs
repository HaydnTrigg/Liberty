
namespace Liberty.Game.Content;
using static Liberty.Game.Content.DockWings_cpp;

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

        StdVector<NpcDirectives?> wing = new();
        CollectFollowers(wing, leader.leader);
        if (wing.size() <= 1)
        {
            return;
        }

        StdVector<NpcShip?> npcs = new();
        StdVector<NpcDirectives?> ships = new();
        for (StdVector<NpcDirectives?>.Iterator it = wing.begin() + 1; it != wing.end(); ++it)
        {
            NpcShip? npc = info.find_npc_ship(it.Value.get_id());
            if (npc != null)
            {
                npcs.push_back(npc);
            }
            else
            {
                MPlayer? player = FindPlayerByShip(it.Value.get_id());
                if (player != null && player.get_ship() != null)
                {
                    ships.push_back(player.get_ship());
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
                ((IRefCounted)npc.get_behavior()).Release();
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
            if (!directives.empty())
            {
                NpcDirective? first = directives.front();
                if (first.get_type() == NPC_DIRECTIVE_DOCK)
                {
                    Pub.AI.DirectiveDockOp dock = ((NpcDockDirective)first).op.Clone();
                    if (FindDockReservation(player_ship.get_id(), ref dock.target, ref index, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<uint>()))
                    {
                        dock.useIndex = true;
                        dock.index = (int)index;
                    }
                    Pub.AI.SubmitDirective(player_ship.get_id(), dock);
                }
            }
            else if (FindDockReservation(player_ship.get_id(), ref target, ref index, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<uint>()))
            {
                Pub.AI.DirectiveDockOp dock = new();
                dock.target = target;
                dock.fireWeapons = 1;
                dock.useIndex = true;
                dock.index = (int)index;
                Pub.AI.SubmitDirective(player_ship.get_id(), dock);
            }
            directives.Delete();
        }
    }

    public static void DockFollowersAtOnce(uint system, uint ship, uint target, int index)
    {
        NpcDirectives? npc = GetSystemInfo(system).find_ship(ship);
        if (npc == null)
        {
            return;
        }

        StdVector<NpcDirectives?> wing = new();
        CollectFollowers(wing, npc.leader);
        if (wing.empty())
        {
            return;
        }

        for (StdVector<NpcDirectives?>.Iterator it = wing.begin() + 1; it != wing.end(); ++it)
        {
            DockReservation reservation = new();
            reservation.system = system;
            reservation.unknown20 = false;
            reservation.ship = it.Value.get_id();
            reservation.index = index;
            reservation.target = target;
            reservation.at_point = false;
            SpaceSupport.dock_requests.push_back(reservation);

            Pub.SpaceObj.Dock(it.Value.get_id(), target, index, PROCEED_DOCK);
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

        StdVector<NpcDirectives?> wing = new();
        CollectFollowers(wing, npc.leader);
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

        StdVector<NpcDirectives?> wing = new();
        CollectFollowers(wing, npc.leader);
        if (wing.empty())
        {
            wing.push_back(npc);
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
            SpaceSupport.dock_requests.push_back(new DockReservation(ship, target, (int)index));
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
        for (StdList<DockReservation>.Iterator it = SpaceSupport.dock_requests.begin(); it != SpaceSupport.dock_requests.end(); ++it)
        {
            DockReservation reservation = it.Value;
            if (reservation.ship == id)
            {
                Pub.SpaceObj.TerminalInfo terminal = new();
                Pub.SpaceObj.GetTerminalInfo(reservation.target, reservation.index, terminal);
                if (terminal.type == (int)TERMINAL_JUMP || terminal.type == (int)TERMINAL_AIRLOCK)
                {
                    CancelDock(ship.get_id(), reservation.target, false);
                }
                return;
            }
        }
    }
}

internal static partial class DockWings_cpp
{
}
