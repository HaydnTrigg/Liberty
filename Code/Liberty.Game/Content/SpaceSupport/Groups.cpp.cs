
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.Groups_cpp;

public partial class SpaceSupport
{
    public NpcShip? pick_leader(List<NpcDirectives?> wing)
    {
        uint large_ships = CreateID("LARGE_SHIPS");
        int best_index = -1;
        NpcShip? best = null;

        for (int index = 0; index < wing.Count; index++)
        {
            if (!wing[index]!.is_npc_ship())
            {
                continue;
            }

            NpcShip ship = (NpcShip)wing[index]!;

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
            best_index = index;
        }

        wing.RemoveAt(best_index);
        wing.Insert(0, best);
        return best;
    }

    public bool replace_leader(NpcShip? leader)
    {
        if (leader == null || IsFollower(leader))
        {
            return false;
        }

        List<NpcDirectives?> followers = CollectFollowers(leader.get_leader_id());
        List<NpcDirectives?> npcs = new();
        List<NpcDirectives?> players = new();

        foreach (NpcDirectives? follower in followers)
        {
            if (IsFollower(follower))
            {
                if (FindPlayerByShip(follower!.get_id()) == null)
                {
                    npcs.Add(follower);
                }
                else
                {
                    players.Add(follower);
                }
            }
        }

        if (npcs.Count == 0)
        {
            foreach (NpcDirectives? player in players)
            {
                LeaveGroup(player);
            }
            return false;
        }

        npcs.AddRange(players);

        NpcShip? new_leader = pick_leader(npcs);

        FormShips(npcs, leader.formation, false);
        new_leader!.copy_directives(leader);
        new_leader.set_behavior(leader.behavior.@object, true, false);

        NpcShip?[] ships = new NpcShip?[] { new_leader, leader };

        SendContentMessage(ALL_OBJECTS, CONTENT_MSG_NEW_LEADER, ships);
        return true;
    }
}

public static partial class Globals
{
    public static List<NpcDirectives?> CollectFollowers(int leader)
    {
        List<NpcDirectives?> followers = new();
        if (leader == -1)
        {
            return followers;
        }

        foreach (SystemInfo system in GetSystemInfos().Values)
        {
            foreach (NpcShip? ship in system.ships)
            {
                if (ship!.leader == leader)
                {
                    followers.Add(ship);
                }
            }
        }
        foreach (KeyValuePair<uint, MPlayer?> player in ContentModule.Current.g_players)
        {
            NpcDirectives? ship = player.Value!.ship;

            if (ship != null && ship.leader == leader)
            {
                followers.Add(ship);
            }
        }

        return SortByFormationPosition(followers);
    }

    public static List<NpcDirectives?> CollectWing(int leader)
    {
        List<NpcDirectives?> wing = new();
        if (leader == -1)
        {
            return wing;
        }

        foreach (SystemInfo system in GetSystemInfos().Values)
        {
            foreach (NpcShip? ship in system.ships)
            {
                if (ship!.leader == leader)
                {
                    wing.Add(ship);
                }
            }
        }

        return SortByFormationPosition(wing);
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

            List<NpcDirectives?> members = CollectFollowers(group);

            NpcDirectives? first = members[0];

            if (IsFollower(first))
            {
                return -8;
            }

            uint target = 0;
            uint dock_index = 0;

            FindDockReservation(first!.get_id(), ref target, ref dock_index);
            if (!IsNullID(target))
            {
                ObjectType type = OBJ_NONE;

                Pub.SpaceObj.GetType(target, ref type);
                if (player != null &&
                    (IsGateLocked(player.get_client(), target) || (type & (OBJ_STATION | OBJ_DOCKING_RING)) != 0))
                {
                    return -9;
                }
            }

            Formation? group_formation = first.formation;
            int count = group_formation!.positions.Count;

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

        List<NpcDirectives?> joining;

        if (ship_lead == ship && ship_group != -1)
        {
            joining = CollectFollowers(ship_group);
            foreach (NpcDirectives? member in joining)
            {
                LeaveGroup(member);
            }
        }
        else
        {
            joining = [ship];
        }

        List<NpcDirectives?> members1 = CollectFollowers(group);

        int position_count = mp_formation.positions.Count;

        foreach (NpcDirectives? member in joining)
        {
            int i = 0;

            while (i < position_count && IsPositionTaken(members1, i))
            {
                i++;
            }
            if (i == position_count)
            {
                return -5;
            }

            member!.set_leader(group, (uint)i, mp_formation);
            UpdateFormation(member);
            members1.Add(member);
        }
        return 0;
    }

    public static void FormUpShips(List<NpcShipInfo> ships, Formation? formation, in Transform spawn)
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

    public static void AddGroupPlayers(NpcDirectives? npc, List<NpcDirectives?> ships)
    {
        List<NpcDirectives?> group = CollectFollowers(npc!.leader);
        foreach (NpcDirectives? member in group)
        {
            if (member!.get_id() == npc.get_id())
            {
                continue;
            }

            MPlayer? player = FindPlayerByShip(member.get_id());

            if (player != null && player.ship != null)
            {
                ships.Add(player.ship);
            }
            BreakFormation(member);
        }
    }

    public static void FormShips(List<NpcDirectives?> ships, Formation? formation, bool join)
    {
        if (ships.Count == 0)
        {
            return;
        }

        NpcDirectives? first = ships[0];

        if (first!.leader != -1 && first.is_npc_ship())
        {
            AddGroupPlayers(first, ships);
        }

        int leader = (int)NextSerialNumber();
        int count = formation!.positions.Count;
        int index = 0;

        for (int ship_index = 0; ship_index < ships.Count; ship_index++)
        {
            NpcDirectives? ship = ships[ship_index];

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
            List<NpcDirectives?> group = CollectFollowers(leader);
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
        foreach (SystemInfo system in GetSystemInfos().Values)
        {
            foreach (NpcShip? ship in system.ships)
            {
                if (ship!.get_leader_id() == leader && !IsFollower(ship))
                {
                    return ship;
                }
            }
        }

        foreach (KeyValuePair<uint, MPlayer?> player in ContentModule.Current.g_players)
        {
            if (player.Value!.has_ship())
            {
                NpcDirectives? ship = player.Value.get_ship();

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
            CancelDock(ship, false);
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
    internal static List<NpcDirectives?> SortByFormationPosition(List<NpcDirectives?> group)
    {
        group.SortAsVisualCpp((a, b) => (int)a!.formation_position < (int)b!.formation_position);
        return group;
    }

    internal static bool IsPlayerPosition(Formation? formation, int index)
    {
        return index < formation!.positions.Count && formation.is_player_position((uint)index);
    }

    internal static bool IsPositionTaken(List<NpcDirectives?> members, int index)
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
