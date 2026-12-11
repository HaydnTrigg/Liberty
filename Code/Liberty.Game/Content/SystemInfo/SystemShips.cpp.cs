
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Linq;
using static Liberty.Game.Content.SystemShips_cpp;

public partial class SystemInfo
{

    public void collect_dock_targets(VectorSet<uint> classes, int rep, uint affiliation, uint exclude, in Vector position, float radius, ObjectType type, List<uint> targets)
    {
        global::System.Span<uint> found = stackalloc uint[32];
        uint count = 0;

        Pub.System.ScanObjects(system_id, found, 32, position, radius, type, ref count);
        for (uint i = 0; i < count; i++)
        {
            if (found[(int)i] == exclude || IsDockDenied(found[(int)i]))
            {
                continue;
            }

            ObjectType object_type = OBJ_NONE;
            Pub.SpaceObj.GetType(found[(int)i], ref object_type);
            if (!CanDockWith(classes, rep, affiliation, 0, found[(int)i]))
            {
                continue;
            }

            if ((object_type & OBJ_GATES) == 0)
            {
                uint faction = rep != -1 ? (uint)rep : affiliation;
                if (!IsDockedAtFactionBase(faction, found[(int)i]))
                {
                    continue;
                }

                uint dock = 0;
                Pub.SpaceObj.GetDockingTarget(found[(int)i], ref dock);
                if (dock != 0)
                {
                    targets.Add(found[(int)i]);
                }
                continue;
            }

            targets.Add(found[(int)i]);
        }
    }

    public uint pick_dock_target(VectorSet<uint> classes, int rep, uint affiliation, uint exclude, in Vector position, float radius, ObjectType type)
    {
        List<uint> targets = new();
        collect_dock_targets(classes, rep, affiliation, exclude, position, radius, type, targets);

        int count = targets.Count;
        if (count == 0)
        {
            return 0;
        }
        return targets[GameRandom.Next(count)];
    }

    public uint pick_target(VectorSet<uint> classes, int rep, uint affiliation, uint exclude, SystemPatrolPath table, int min, int max, float min_distance, ObjectType type)
    {
        VectorSet<PatrolPathObject> entries = new();
        table.collect(entries, min, max, type);

        List<uint> targets = new(entries.Count);
        foreach (PatrolPathObject entry in entries)
        {
            uint @object = entry.@object;
            if (@object == exclude)
            {
                continue;
            }

            float distance = 0.0f;
            if (exclude != 0)
            {
                Vector from = default;
                Vector to = default;
                Matrix3 orientation = default;
                Pub.SpaceObj.GetLocation(exclude, ref from, ref orientation);
                Pub.SpaceObj.GetLocation(@object, ref to, ref orientation);
                distance = (to - from).MagnitudeSquared();
            }

            if (!(distance >= min_distance))
            {
                continue;
            }

            ObjectType object_type = OBJ_NONE;
            if (IsDockTarget(classes, rep, affiliation, @object, ref object_type))
            {
                targets.Add(@object);
            }
        }

        if (targets.Count == 0)
        {
            return 0;
        }

        int count = targets.Count;
        return targets[GameRandom.Next(count)];
    }

    public void send_comm(uint sender, uint receiver, uint line, uint voice, uint name, Costume? costume, float delay)
    {
        SendNpcComm(sender, receiver, [line], voice, name, costume, 0, delay, true);
    }

    public void cancel_comm(uint comm)
    {
        foreach (NpcShip? ship in ships)
        {
            ship!.cancel_comm(comm);
        }

        foreach (NpcPersonality @object in objects)
        {
            @object.cancel_comm(comm);
        }

        foreach (MPlayer? player in players)
        {
            if (player!.ship != null)
            {
                player.ship.cancel_comm(comm);
            }
        }
    }

    public void add_player(MPlayer? player)
    {
        players.AddUnique(player);
    }

    public void despawn_all()
    {
        foreach (MPlayer? player in players)
        {
            if (player!.ship != null)
            {
                return;
            }
        }

        List<NpcShip?> ship_list = new(ships);
        foreach (NpcShip? ship in ship_list)
        {
            ship!.destroy();
        }

        destroy_solars();
    }

    public void remove_player(MPlayer? player)
    {
        players.Remove(player);
        if (Pub.SinglePlayer())
        {
            despawn_all();
        }
    }

    public void player_changed()
    {
        if (Pub.SinglePlayer())
        {
            despawn_all();
        }
    }

    public VectorSet<MPlayer?> get_players()
    {
        return players;
    }

    public bool is_near_player(in Vector position, float radius, ref float nearest)
    {
        float radius_squared = radius * radius;
        bool near_player = false;

        nearest = -1.0f;
        foreach (MPlayer? player in players)
        {
            NpcDirectives? @object = player!.ship;
            if (@object == null)
            {
                continue;
            }

            float distance = (position - @object.get_position()).MagnitudeSquared();
            near_player = distance <= radius_squared;
            if (near_player)
            {
                nearest = -1.0f;
                break;
            }

            if (nearest == -1.0f || distance < nearest)
            {
                nearest = distance;
            }
        }

        return near_player;
    }

    public void get_players_near(in Vector position, float radius, List<MPlayer?> nearby)
    {
        nearby.Clear();

        float radius_squared = radius * radius;
        foreach (MPlayer? player in players)
        {
            if (player!.has_ship() && (position - player.get_ship()!.get_position()).MagnitudeSquared() <= radius_squared)
            {
                nearby.Add(player);
            }
        }
    }

    public bool is_seen_by_player(in Vector position, float range, float angle)
    {
        foreach (MPlayer? player in players)
        {
            NpcDirectives? @object = player!.ship;
            if (@object != null && IsInView(position, @object.get_transform(), range, angle))
            {
                return true;
            }
        }
        return false;
    }

    public bool is_near_player_lane_end(in Vector position, float radius)
    {
        float radius_squared = radius * radius;

        foreach (MPlayer? player in players)
        {
            NpcDirectives? @object = player!.ship;
            if (@object == null || !@object.in_trade_lane())
            {
                continue;
            }

            uint first = 0;
            uint last = 0;
            Vector ring = default;
            Matrix3 orientation = default;

            @object.get_lane_rings(ref first, ref last);
            Pub.SpaceObj.GetLocation(last, ref ring, ref orientation);
            if ((position - ring).MagnitudeSquared() <= radius_squared)
            {
                return true;
            }
        }
        return false;
    }

    public bool is_near_player_lane(in Vector position, float radius)
    {
        float radius_squared = radius * radius;

        foreach (MPlayer? player in players)
        {
            NpcDirectives? @object = player!.ship;
            if (@object == null || !@object.in_trade_lane())
            {
                continue;
            }

            uint first = 0;
            uint last = 0;
            Vector start = default;
            Vector end = default;
            Vector nearest = default;
            Matrix3 orientation = default;

            @object.get_lane_rings(ref first, ref last);
            Pub.SpaceObj.GetLocation(first, ref start, ref orientation);
            Pub.SpaceObj.GetLocation(last, ref end, ref orientation);
            if (GetSegmentDistance(position, start, end, ref nearest) <= radius_squared)
            {
                return true;
            }
        }
        return false;
    }

    public bool is_player_target(uint ship)
    {
        if (!Pub.SinglePlayer())
        {
            return false;
        }

        foreach (MPlayer? player in players)
        {
            NpcDirectives? @object = player!.ship;
            if (@object != null)
            {
                uint target = 0;
                Pub.SpaceObj.GetTarget(@object.get_id(), ref target);
                if (target == ship)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public bool create_ship(NpcShipInfo info, uint queue, out NpcShip? ship)
    {
        NpcShipInfo ship_info = info.Clone();
        ship_info.system = this;

        if (!IsNullID(queue))
        {
            bool queued = QueueNpcShip(ship_info, queue, out ship);
            ship_info.Delete();
            return queued;
        }

        NpcShip created = new NpcShip(ship_info);
        ship = created;
        ships.Add(created);

        ObjDistance? @object = created;
        SendContentMessage(ALL_OBJECTS, CONTENT_MSG_NPC_CREATED, @object);
        ship_info.Delete();
        return false;
    }

    public void create_ships(List<NpcShipInfo> infos, uint queue, List<NpcShip?>? created)
    {
        foreach (NpcShipInfo info in infos)
        {
            bool queued = create_ship(info, queue, out NpcShip? ship);
            if (queued && info.controller == ContentModule.Current.g_space_pop_controller)
            {
                return;
            }

            if (created != null && ship != null)
            {
                created.Add(ship);
            }
        }
    }

    public void jump_in(NpcShip? ship, uint gate)
    {
        add_ship(ship);
        Pub.SpaceObj.JumpIn(ship!.get_id(), gate);
    }

    public NpcDirectives? find_ship(uint id)
    {
        foreach (MPlayer? player in players)
        {
            NpcDirectives? @object = player!.ship;
            if (@object != null && @object.id == id)
            {
                return @object;
            }
        }
        return find_npc_ship(id);
    }

    public NpcShip? find_npc_ship(uint id)
    {
        foreach (NpcShip? ship in ships)
        {
            if (ship!.id == id)
            {
                return ship;
            }
        }
        return null;
    }

    public NpcShip? find_npc_ship(string nickname)
    {
        foreach (NpcShip? ship in ships)
        {
            string name = ship!.nickname;
            if (nickname == name)
            {
                return ship;
            }
        }
        return null;
    }

    public ObjDistance? find_object(uint id)
    {
        ObjDistance? @object = find_ship(id);
        if (@object == null)
        {
            foreach (NpcPersonality npc in objects)
            {
                if (npc.id == id)
                {
                    @object = npc;
                }
            }
        }
        return @object;
    }

    public uint find_object_id(string nickname, uint mission)
    {
        if (nickname.Length == 0)
        {
            return 0;
        }

        if (nickname == PLAYER_NICKNAME)
        {
            MPlayer? player = FindPlayerByMission(mission);
            if (player == null && Pub.SinglePlayer() && ContentModule.Current.g_players.Count != 0)
            {
                player = ContentModule.Current.g_players.First().Value;
            }
            return player != null && player.ship != null ? player.ship.id : 0;
        }

        NpcShip? ship = find_npc_ship(nickname);
        if (ship != null)
        {
            return ship.get_id();
        }

        uint id = Pub.GetNicknameId(nickname);
        return IsSolar(id) ? id : 0;
    }

    public void set_ships_voices(bool clear)
    {
        foreach (NpcShip? ship in ships)
        {
            ship!.set_quiet(!clear);
        }
    }

    public float get_despawn_rate(NpcShip? ship)
    {
        if (ship!.in_trade_lane())
        {
            return -1.0f;
        }

        Vector position = ship.get_position();
        float nearest = 0;
        if (is_near_player(position, 2500.0f, ref nearest))
        {
            return -1.0f;
        }
        if (Pub.SinglePlayer() && is_seen_by_player(position, 4000.0f, 70.0f))
        {
            return -1.0f;
        }
        if (is_near_player_lane_end(position, 4000.0f) || is_near_player_lane(position, 2500.0f))
        {
            return -1.0f;
        }
        return GetDespawnRate(nearest);
    }

    public void update_ships(float delta)
    {
        if (ships.Count == 0)
        {
            return;
        }

        List<NpcShip?> despawn = new();

        foreach (NpcShip? ship in ships)
        {
            if (IsFollower(ship))
            {
                ResetDespawnTimer(ship);
                continue;
            }
            if (ship!.get_despawn_time() == NO_DESPAWN_TIME)
            {
                continue;
            }

            float rate = get_despawn_rate(ship) * delta;
            if (rate < 0.0f)
            {
                ResetDespawnTimer(ship);
                continue;
            }
            if (!CountDownDespawnTimer(ship, rate) || is_player_target(ship.id))
            {
                continue;
            }

            if (ship.leader == -1)
            {
                despawn.Add(ship);
                continue;
            }

            List<NpcDirectives?> group = CollectFollowers(ship.get_leader_id());

            bool seen = false;
            foreach (NpcDirectives? member in group)
            {
                if (FindPlayerByShip(member!.get_id()) != null || is_player_target(member.id))
                {
                    seen = true;
                    break;
                }
            }

            if (!seen)
            {
                foreach (NpcDirectives? member in group)
                {
                    despawn.Add((NpcShip?)member);
                }
            }
        }

        foreach (NpcShip? ship in despawn)
        {
            ship!.destroy();
        }
    }

    public void remove_ship(uint id, bool destroy)
    {
        for (int index = 0; index < ships.Count; index++)
        {
            NpcShip ship = ships[index]!;
            if (ship.id == id)
            {
                if (destroy)
                {
                    ship.Delete();
                }
                ships.RemoveAt(index);
                return;
            }
        }
    }

    public void add_ship(NpcShip? ship)
    {
        ships.Add(ship);
        ship!.set_system(this);
    }

    public void add_solar(uint solar)
    {
        solars.Add(solar);
    }

    public void remove_solar(uint solar)
    {
        if (solars.Remove(solar))
        {
            int rep = 0;
            if (Pub.SpaceObj.GetRep(solar, ref rep))
            {
                Pub.Reputation.Free(rep);
            }
        }

        far_solars.Remove(solar);
    }

    public void set_far_solar(uint solar, bool add)
    {
        if (add)
        {
            if (!far_solars.Contains(solar))
            {
                far_solars.Add(solar);
            }
        }
        else
        {
            far_solars.Remove(solar);
        }
    }

    public List<uint> get_solars()
    {
        return solars;
    }

    public void destroy_solars()
    {
        List<uint> solar_list = new(solars);
        foreach (uint solar in solar_list)
        {
            Pub.SpaceObj.Destroy(solar, VANISH);
            remove_solar(solar);
        }
    }

    public void despawn_far_solars()
    {
        if (far_solars.Count == 0)
        {
            return;
        }

        List<uint> distant = new();
        foreach (uint solar in far_solars)
        {
            Vector position = default;
            Matrix3 orientation = default;
            float nearest = 0;

            Pub.SpaceObj.GetLocation(solar, ref position, ref orientation);
            if (!is_near_player(position, SOLAR_DESPAWN_RANGE, ref nearest))
            {
                distant.Add(solar);
            }
        }

        foreach (uint solar in distant)
        {
            Pub.SpaceObj.Destroy(solar, VANISH);
            remove_solar(solar);
        }
    }
}

internal static partial class SystemShips_cpp
{
    internal const float NO_DESPAWN_TIME = -1.0f;
    internal const float SOLAR_DESPAWN_RANGE = 10000.0f;

    internal static bool IsDockTarget(VectorSet<uint> classes, int rep, uint affiliation, uint @object, ref ObjectType object_type)
    {
        if (IsDockDenied(@object))
        {
            return false;
        }

        Pub.SpaceObj.GetType(@object, ref object_type);
        if (!CanDockWith(classes, rep, affiliation, 0, @object))
        {
            return false;
        }

        if ((object_type & OBJ_GATES) == 0)
        {
            uint faction = rep != -1 ? (uint)rep : affiliation;
            if (!IsDockedAtFactionBase(faction, @object))
            {
                return false;
            }
        }
        return true;
    }

    internal static float GetDespawnRate(float nearest)
    {
        if (nearest > 6250000.0f)
        {
            float rate = (float)((global::System.Math.Sqrt(nearest) - 2500.0) * 0.01 + 1.0);
            return rate > 15.0f ? 15.0f : rate;
        }
        return 15.0f;
    }

    internal static void ResetDespawnTimer(NpcShip? ship)
    {
        if (ship!.despawn_timer < ship.despawn_time)
        {
            ship.set_despawn_timer(ship.despawn_time);
        }
    }

    internal static bool CountDownDespawnTimer(NpcShip? ship, float rate)
    {
        if (ship!.despawn_timer < 0.0f)
        {
            return false;
        }

        ship.set_despawn_timer(ship.despawn_timer - rate);
        if (ship.despawn_timer < 0.0f)
        {
            ship.set_despawn_timer(0.0f);
            return true;
        }
        return false;
    }
}
