
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Groups_cpp;

public partial class SpaceSupport
{
    public NpcShip? pick_leader(StdList<NpcDirectives?> wing)
    {
        uint large_ships = CreateID("LARGE_SHIPS");
        StdList<NpcDirectives?>.Iterator best_it = wing.end();
        NpcShip? best = null;

        for (StdList<NpcDirectives?>.Iterator it = wing.begin(); it != wing.end(); ++it)
        {
            if (!it.Value!.is_npc_ship())
            {
                continue;
            }

            NpcShip ship = (NpcShip)it.Value;

            if (best != null)
            {
                bool large = ship.is_class_member(large_ships);
                bool best_large = best.is_class_member(large_ships);

                if (large != best_large ? !large : best.get_rank() >= ship.get_rank())
                {
                    continue;
                }
            }
            best = ship;
            best_it = it;
        }

        wing.erase(best_it);
        wing.push_front(best);
        return best;
    }

    public bool replace_leader(SystemInfo? system, NpcShip? leader)
    {
        if (leader == null || IsFollower(leader))
        {
            return false;
        }

        VectorSet<NpcDirectives?> followers = new();
        StdList<NpcDirectives?> npcs = new();
        StdList<NpcDirectives?> players = new();

        CollectFollowers(followers, leader.get_leader_id());
        foreach (NpcDirectives? follower in followers)
        {
            if (IsFollower(follower))
            {
                if (FindPlayerByShip(follower!.get_id()) == null)
                {
                    npcs.push_back(follower);
                }
                else
                {
                    players.push_back(follower);
                }
            }
        }

        if (npcs.empty())
        {
            foreach (NpcDirectives? player in players)
            {
                LeaveGroup(player);
            }
            return false;
        }

        foreach (NpcDirectives? player in players)
        {
            npcs.push_back(player);
        }

        NpcShip? new_leader = pick_leader(npcs);

        FormShips(npcs, leader.formation, false);
        new_leader!.copy_directives(leader);
        new_leader.set_behavior(leader.behavior.ptr, true, false);

        NpcShip?[] ships = new NpcShip?[] { new_leader, leader };

        SendContentMessage(ALL_OBJECTS, CONTENT_MSG_NEW_LEADER, ships);
        return true;
    }
}

public static partial class Globals
{
    public static void CollectFollowers(StdVector<NpcDirectives?> followers, int leader)
    {
        if (leader == -1)
        {
            return;
        }

        StdMap<uint, SystemInfo> systems = GetSystemInfos();

        for (StdMap<uint, SystemInfo>.Iterator system = systems.begin(); system != systems.end(); ++system)
        {
            foreach (NpcShip? ship in system.Value.second.ships)
            {
                if (ship!.leader == leader)
                {
                    followers.push_back(ship);
                }
            }
        }
        for (StdMap<uint, MPlayer?>.Iterator player = g_players.begin(); player != g_players.end(); ++player)
        {
            NpcDirectives? ship = player.Value.second!.ship;

            if (ship != null && ship.leader == leader)
            {
                followers.push_back(ship);
            }
        }

        Std.sort(followers.begin(), followers.end(), FormationIndexLess);
    }

    public static void CollectWing(StdVector<NpcDirectives?> wing, int leader)
    {
        if (leader == -1)
        {
            return;
        }

        StdMap<uint, SystemInfo> systems = GetSystemInfos();

        for (StdMap<uint, SystemInfo>.Iterator system = systems.begin(); system != systems.end(); ++system)
        {
            foreach (NpcShip? ship in system.Value.second.ships)
            {
                if (ship!.leader == leader)
                {
                    wing.push_back(ship);
                }
            }
        }

        Std.sort(wing.begin(), wing.end(), FormationIndexLess);
    }

    public static int JoinFormation(uint ship_id, uint leader_id, SystemInfo? system)
    {
        NpcDirectives? leader = system!.find_ship(leader_id);

        if (leader == null)
        {
            return -4;
        }

        NpcDirectives? ship = system.find_ship(ship_id);

        if (ship == null)
        {
            return -3;
        }

        int ship_group = ship.leader;
        int group = leader.leader;
        NpcDirectives? ship_lead = ship.get_leader();
        NpcDirectives? leader_lead = leader.get_leader();
        MPlayer? player = FindPlayerByShip(ship_id);
        MPlayer? leader_player = FindPlayerByShip(leader_id);
        bool multiplayer = !Pub.SinglePlayer() && (player != null || leader_player != null);
        Formation? mp_formation = FindFormation(CreateID("multiplayer_freighter"));
        Formation? formation = FindFormation(CreateID("freighter_basic"));

        if (mp_formation == null || formation == null)
        {
            return -8;
        }

        if (!multiplayer)
        {
            if (group == -1)
            {
                group = (int)NextSerialNumber();
                leader.set_leader(group, 0, formation);
                UpdateFormation(leader);
            }
            if (ship_group == group)
            {
                return -1;
            }

            StdVector<NpcDirectives?> members = new();

            CollectFollowers(members, group);

            NpcDirectives? first = members[0];

            if (IsFollower(first))
            {
                return -8;
            }

            uint target = 0;
            uint dock_index = 0;

            FindDockReservation(first!.get_id(), ref target, ref dock_index, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<uint>());
            if (!IsNullID(target))
            {
                uint type = 0;

                Pub.SpaceObj.GetType(target, ref type);
                if (player != null &&
                    (IsGateLocked(player.get_client(), target) || (type & (OBJ_STATION | OBJ_DOCKING_RING)) != 0))
                {
                    return -9;
                }
            }

            Formation? group_formation = first.formation;
            int count = group_formation!.positions.size();

            for (int i = 0; i < count; i++)
            {
                if (!IsPositionTaken(members, i) && group_formation.is_player_position((uint)i) == (player != null))
                {
                    ship.set_leader(first.get_leader_id(), (uint)i, group_formation);
                    return 0;
                }
            }
            return -5;
        }

        if (player != null && leader_player != null && !player.is_group_member(leader_player.get_client()))
        {
            return -8;
        }
        if (ship_lead != null && ship_lead == leader_lead)
        {
            return -1;
        }

        if (group == -1)
        {
            group = (int)NextSerialNumber();
            leader.set_leader(group, 0, mp_formation);
            UpdateFormation(leader);
        }

        StdVector<NpcDirectives?> joining = new();

        if (ship_lead == ship && ship_group != -1)
        {
            CollectFollowers(joining, ship_group);
            foreach (NpcDirectives? member in joining)
            {
                LeaveGroup(member);
            }
        }
        else
        {
            joining.push_back(ship);
        }

        StdVector<NpcDirectives?> members1 = new();

        CollectFollowers(members1, group);

        int count1 = mp_formation.positions.size();

        foreach (NpcDirectives? member in joining)
        {
            int i = 0;

            while (i < count1 && IsPositionTaken(members1, i))
            {
                i++;
            }
            if (i == count1)
            {
                return -5;
            }

            member!.set_leader(group, (uint)i, mp_formation);
            UpdateFormation(member);
            members1.push_back(member);
        }
        return 0;
    }

    public static void FormUpShips(StdList<NpcShipInfo> ships, Formation? formation, in Transform spawn)
    {
        int leader = (int)NextSerialNumber();
        int index = 0;

        foreach (NpcShipInfo ship in ships)
        {
            if (!IsPlayerPosition(formation, index))
            {
                ship.formation_position = (uint)index;
                ship.formation = formation;
                ship.leader = leader;
            }
            index++;
        }

        Vector position = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 orientation = new Matrix3();

        orientation = Matrix3.Identity;
        foreach (NpcShipInfo ship in ships)
        {
            formation!.get_placement(ship.formation_position, ref position, ref orientation);
            ship.position = spawn * position;
            ship.orientation = spawn.Orientation * orientation;
        }
    }

    public static void AddGroupPlayers(NpcDirectives? npc, StdList<NpcDirectives?> ships)
    {
        StdVector<NpcDirectives?> group = new();

        CollectFollowers(group, npc!.leader);
        foreach (NpcDirectives? member in group)
        {
            if (member!.get_id() == npc.get_id())
            {
                continue;
            }

            MPlayer? player = FindPlayerByShip(member.get_id());

            if (player != null && player.ship != null)
            {
                ships.push_back(player.ship);
            }
            BreakFormation(member);
        }
    }

    public static void FormShips(StdList<NpcDirectives?> ships, Formation? formation, bool join)
    {
        if (ships.empty())
        {
            return;
        }

        NpcDirectives? first = ships.front();

        if (first!.leader != -1 && first.is_npc_ship())
        {
            AddGroupPlayers(first, ships);
        }

        int leader = (int)NextSerialNumber();
        int count = formation!.positions.size();
        int index = 0;

        for (StdList<NpcDirectives?>.Iterator it = ships.begin(); it != ships.end(); ++it)
        {
            NpcDirectives? ship = it.Value;

            if (FindPlayerByShip(ship!.get_id()) == null && !IsPlayerPosition(formation, index))
            {
                if (join && ship.formation_position == 0)
                {
                    AddGroupPlayers(ship, ships);
                }
                ship.set_leader(leader, (uint)index, formation);
                index++;
                UpdateFormation(ship);
            }
        }

        foreach (NpcDirectives? ship in ships)
        {
            if (FindPlayerByShip(ship!.get_id()) == null)
            {
                continue;
            }
            while (index < count && !formation.is_player_position((uint)index))
            {
                index++;
            }
            if (index < count)
            {
                ship.set_leader(leader, (uint)index, formation);
                UpdateFormation(ship);
            }
        }
    }

    public static void BreakFormation(NpcDirectives? npc)
    {
        int leader = npc!.leader;

        if (FindGroupLeader(leader) == npc)
        {
            StdVector<NpcDirectives?> group = new();

            CollectFollowers(group, leader);
            foreach (NpcDirectives? member in group)
            {
                LeaveGroup(member);
                UpdateFormation(member);
            }
        }
        else if (leader != -1)
        {
            npc.set_leader(-1, unchecked((uint)(-1)), null);
            UpdateFormation(npc);
        }
    }

    public static void UpdateFormation(NpcDirectives? npc)
    {
        Formation? formation = npc!.formation;
        int leader = npc.leader;
        Vector offset = new Vector(0.0f, 0.0f, 0.0f);

        if (formation != null)
        {
            offset = formation.get_position((uint)npc.get_formation_position());
        }

        Pub.AI.SetPersonalityParams @params = new();

        if (IsFollower(npc))
        {
            NpcDirectives? lead = FindGroupLeader(leader);

            if (lead != null)
            {
                @params.stateGraph = Pub.StateGraph.get_state_graph(Pub.AI.get_state_graph_id(npc.get_id()),
                    (Pub.StateGraph.Type)1);
                Pub.AI.SubmitState(npc.get_id(), @params);
                Pub.AI.update_formation_state(npc.get_id(), lead.get_id(), offset);
            }
        }
        else
        {
            @params.stateGraph = Pub.StateGraph.get_state_graph(Pub.AI.get_state_graph_id(npc.get_id()),
                (Pub.StateGraph.Type)0);
            Pub.AI.SubmitState(npc.get_id(), @params);
            Pub.AI.update_formation_state(npc.get_id(), leader == -1 ? 0 : npc.get_id(), offset);
        }
    }

    public static NpcDirectives? FindGroupLeader(int leader)
    {
        StdMap<uint, SystemInfo> systems = GetSystemInfos();

        for (StdMap<uint, SystemInfo>.Iterator system = systems.begin(); system != systems.end(); ++system)
        {
            foreach (NpcShip? ship in system.Value.second.ships)
            {
                if (ship!.get_leader_id() == leader && !IsFollower(ship))
                {
                    return ship;
                }
            }
        }

        for (StdMap<uint, MPlayer?>.Iterator player = g_players.begin(); player != g_players.end(); ++player)
        {
            if (player.Value.second!.has_ship())
            {
                NpcDirectives? ship = player.Value.second.get_ship();

                if (ship!.get_leader_id() == leader && !IsFollower(ship))
                {
                    return ship;
                }
            }
        }
        return null;
    }

    public static void RelocateShip(uint ship, uint system, in Vector position, in Matrix3 orientation)
    {
        Pub.SpaceObj.Relocate(ship, system, position, orientation);
        if (system == 0)
        {
            CancelDock(ship, 0, false);
        }
        UpdateDockReservations();
    }

    public static bool IsInView(in Vector position, in Transform view, float range, float angle)
    {
        return IsInViewCone(position, view, range, angle);
    }

    public static int CountShipsInView(SystemInfo? system, in Transform view, float near_range, float range, global::System.ReadOnlySpan<uint> member)
    {
        float near_squared = near_range * near_range;
        int count = 0;

        foreach (NpcShip? ship in system!.ships)
        {
            if (ship!.unknown5A8)
            {
                continue;
            }

            Vector position = ship.get_position();

            if (((view.Translation - position).MagnitudeSquared() <= near_squared ||
                    (range > 0.0f && IsInViewCone(position, view, range, 70.0f))) &&
                (member.IsEmpty || ship.is_member(member[0])))
            {
                count++;
            }
        }
        return count;
    }
}

internal static partial class Groups_cpp
{
    internal static bool FormationIndexLess(NpcDirectives? a, NpcDirectives? b)
    {
        return (int)a!.formation_position < (int)b!.formation_position;
    }

    internal static bool IsPlayerPosition(Formation? formation, int index)
    {
        return index < formation!.positions.size() && formation.is_player_position((uint)index);
    }

    internal static bool IsPositionTaken(StdVector<NpcDirectives?> members, int index)
    {
        foreach (NpcDirectives? member in members)
        {
            if (member!.get_formation_position() == index)
            {
                return true;
            }
        }
        return false;
    }

    internal static void LeaveGroup(NpcDirectives? npc)
    {
        LeaveLeader(npc!.get_system()!.find_ship(npc.get_id()));
    }

    internal static bool IsInViewCone(in Vector position, in Transform view, float range, float angle)
    {
        Vector offset = position - view.Translation;

        if (offset.Magnitude() > range)
        {
            return false;
        }

        Vector forward = -view.Orientation.GetK();
        float cosine = Vector.Dot(forward, offset) / (forward.Magnitude() * offset.Magnitude());

        return cosine >= global::System.Math.Cos((double)(angle * 0.5f * MathConstants.DegreesToRadians));
    }
}
