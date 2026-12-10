
namespace Liberty.Game.Content;
using static Liberty.Game.Content.SystemShips_cpp;

public partial class SystemInfo
{

    public int collect_dock_targets(VectorSet<uint> classes, int rep, uint affiliation, uint exclude, in Vector position, float radius, uint type, StdVector<uint> targets)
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

            uint object_type = 0;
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
                    targets.push_back(found[(int)i]);
                }
                continue;
            }

            targets.push_back(found[(int)i]);
        }

        return targets.size();
    }

    public uint pick_dock_target(VectorSet<uint> classes, int rep, uint affiliation, uint exclude, in Vector position, float radius, uint type)
    {
        StdVector<uint> targets = new();
        collect_dock_targets(classes, rep, affiliation, exclude, position, radius, type, targets);

        int count = targets.size();
        if (count == 0)
        {
            return 0;
        }
        return targets[CRuntime.rand() * count / 0x8000];
    }

    public uint pick_target(VectorSet<uint> classes, int rep, uint affiliation, uint exclude, SystemPatrolPath table, int min, int max, float min_distance, uint type)
    {
        VectorSet<PatrolPathObject> entries = new();
        table.collect(entries, min, max, type);

        StdVector<uint> targets = new();
        targets.reserve(entries.size());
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

            uint object_type = 0;
            if (IsDockTarget(classes, rep, affiliation, @object, ref object_type))
            {
                targets.push_back(@object);
            }
        }

        if (targets.empty())
        {
            return 0;
        }

        int count = targets.size();
        return targets[CRuntime.rand() * count / 0x8000];
    }

    public int send_comm(uint sender, uint receiver, uint line, uint voice, uint name, in Costume costume, float delay)
    {
        return SendNpcComm(this, sender, receiver, ref line, 1, voice, name, in costume, 0, delay, true);
    }

    public void cancel_comm(uint sender, uint arg1, uint comm)
    {
        foreach (NpcShip? ship in ships)
        {
            ship!.cancel_comm(sender, comm, true);
        }

        foreach (NpcPersonality @object in objects)
        {
            @object.cancel_comm(sender, comm, true);
        }

        foreach (MPlayer? player in players)
        {
            if (player!.ship != null)
            {
                player.ship.cancel_comm(sender, comm, true);
            }
        }
    }

    public void add_player(MPlayer? player)
    {
        players.insert(player);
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

        StdList<NpcShip?> ship_list = ships.Clone();
        foreach (NpcShip? ship in ship_list)
        {
            ship!.destroy();
        }

        destroy_solars();
    }

    public void remove_player(MPlayer? player)
    {
        players.remove(player);
        if (Pub.SinglePlayer())
        {
            despawn_all();
        }
    }

    public void player_changed(MPlayer? arg0)
    {
        if (Pub.SinglePlayer())
        {
            despawn_all();
        }
    }

    public StdVector<MPlayer?> get_players()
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

    public void get_players_near(in Vector position, float radius, StdVector<MPlayer?> nearby)
    {
        nearby.clear();

        float radius_squared = radius * radius;
        foreach (MPlayer? player in players)
        {
            if (player!.has_ship() && (position - player.get_ship()!.get_position()).MagnitudeSquared() <= radius_squared)
            {
                nearby.push_back(player);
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

    public int create_ship(NpcShipInfo info, uint queue, ref NpcShip? ship)
    {
        NpcShipInfo ship_info = info.Clone();
        ship_info.system = this;

        if (!IsNullID(queue))
        {
            int queued = QueueNpcShip(ship_info, queue, ref ship);
            ship_info.Delete();
            return queued;
        }

        NpcShip created = new NpcShip(ship_info);
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref ship))
        {
            ship = created;
        }
        ships.push_back(created);

        ObjDistance? @object = created;
        SendContentMessage(ALL_OBJECTS, CONTENT_MSG_NPC_CREATED, @object);
        ship_info.Delete();
        return 0;
    }

    public int create_ships(StdList<NpcShipInfo> infos, uint queue, StdList<NpcShip?>? created)
    {
        foreach (NpcShipInfo info in infos)
        {
            NpcShip? ship = null;
            int code = create_ship(info, queue, ref ship);
            if (code != 0 && info.controller == g_space_pop_controller)
            {
                return code;
            }

            if (created != null && ship != null)
            {
                created.push_back(ship);
            }
        }
        return 0;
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
            if (CRuntime.StrCmp(nickname, name) == 0)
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

        if (CRuntime.StrCmp(nickname, PLAYER_NICKNAME) == 0)
        {
            MPlayer? player = FindPlayerByMission(mission);
            if (player == null && Pub.SinglePlayer() && !g_players.empty())
            {
                player = g_players.begin().Value.second;
            }
            return player != null && player.ship != null ? player.ship.id : 0;
        }

        NpcShip? ship = find_npc_ship(nickname);
        if (ship != null)
        {
            return ship.get_id();
        }

        uint id = Pub.GetNicknameId(nickname);
        return IsSolar(id, this) ? id : 0;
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
        if (ships.empty())
        {
            return;
        }

        StdList<NpcShip?> despawn = new();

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
                despawn.push_back(ship);
                continue;
            }

            StdVector<NpcDirectives?> group = new();
            CollectFollowers(group, ship.get_leader_id());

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
                    despawn.push_back((NpcShip?)member);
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
        for (StdList<NpcShip?>.Iterator it = ships.begin(); it != ships.end(); ++it)
        {
            if (it.Value!.id == id)
            {
                if (destroy)
                {
                    it.Value.Delete();
                }
                ships.erase(it);
                return;
            }
        }
    }

    public void add_ship(NpcShip? ship)
    {
        ships.push_back(ship);
        ship!.set_system(this);
    }

    public void add_solar(uint solar)
    {
        solars.push_back(solar);
    }

    public void remove_solar(uint solar)
    {
        StdVector<uint>.Iterator it = Std.find(solars.begin(), solars.end(), solar);
        if (it != solars.end())
        {
            solars.erase(it);

            int rep = 0;
            if (Pub.SpaceObj.GetRep(solar, ref rep) == 0)
            {
                Pub.Reputation.Free(rep);
            }
        }

        it = Std.find(far_solars.begin(), far_solars.end(), solar);
        if (it != far_solars.end())
        {
            far_solars.erase(it);
        }
    }

    public void set_far_solar(uint solar, bool add)
    {
        StdVector<uint>.Iterator it = Std.find(far_solars.begin(), far_solars.end(), solar);
        if (add)
        {
            if (it == far_solars.end())
            {
                far_solars.push_back(solar);
            }
        }
        else if (it != far_solars.end())
        {
            far_solars.erase(it);
        }
    }

    public StdVector<uint> get_solars()
    {
        return solars;
    }

    public void destroy_solars()
    {
        StdVector<uint> solar_list = solars.Clone();
        foreach (uint solar in solar_list)
        {
            Pub.SpaceObj.Destroy(solar, VANISH);
            remove_solar(solar);
        }
    }

    public void despawn_far_solars(float arg0)
    {
        if (far_solars.empty())
        {
            return;
        }

        StdVector<uint> distant = new();
        foreach (uint solar in far_solars)
        {
            Vector position = default;
            Matrix3 orientation = default;
            float nearest = 0;

            Pub.SpaceObj.GetLocation(solar, ref position, ref orientation);
            if (!is_near_player(position, SOLAR_DESPAWN_RANGE, ref nearest))
            {
                distant.push_back(solar);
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

    internal static bool IsDockTarget(VectorSet<uint> classes, int rep, uint affiliation, uint @object, ref uint object_type)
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
