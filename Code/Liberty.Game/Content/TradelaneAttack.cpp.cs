
namespace Liberty.Game.Content;
using static Liberty.Game.Content.TradelaneAttack_cpp;

public partial class TLParams
{
    public TLParams()
    {
        attack_chance = 20;
        attack_chance_read_in = 20;
        direction = 1;
        ring = 0;
        next_ring = 0;
        target_lane = 0;
        zone = null;
    }

    public override void dump(CFile? file)
    {
        CFile.fprintf(file!, "encounter_type = %s\n", "TL_Attack");
        CFile.fprintf(file!, "tl_attack_chance = %d\n", attack_chance);
        CFile.fprintf(file!, "tl_attack_chance_read_in = %d\n", attack_chance_read_in);

        foreach (ref StdPair<RandomEncounterParams.ShipGroup, float> group in groups)
        {
            CFile.fprintf(file!, "saved_formation = %u, %f, %d, %d", group.first.name.id, group.first.weight,
                group.first.min_ships, group.first.max_ships);
            foreach (ref StdPair<VectorSet<uint>, float> choice in group.first.choices)
            {
                ID_String ship_class = new();
                PickShipClass(ref ship_class, choice.first);
                CFile.fprintf(file!, ", %u, %f", ship_class.id, choice.second);
            }
            CFile.fprintf(file!, "\n");
        }

        if (min_forms != 0)
        {
            if (max_forms == 0)
            {
                max_forms = groups.size();
            }
            CFile.fprintf(file!, "num_forms = %d, %d\n", min_forms, max_forms);
        }

        if (target_lane != 0)
        {
            CFile.fprintf(file!, "target_tradelane = %u\n", target_lane);
        }

        if (target_name.Length != 0)
        {
            CFile.fprintf(file!, "target_ship_name = %s\n", target_name);
        }

        if (faction != -1)
        {
            CFile.fprintf(file!, "attacker_rep = %d\n", faction);
        }

        if (pilot.id != 0)
        {
            CFile.fprintf(file!, "pilot_id = %u\n", pilot.id);
        }
    }

    public bool create_ships(in Transform spawn, int count, DirectiveList directives, StdList<VectorSet<uint>>? classes, StdList<string>? names)
    {
        StdList<StdPair<RandomEncounterParams.ShipGroup, float>>.Iterator group = groups.Pick();
        if (group == groups.end())
        {
            return false;
        }
        if (count == -1)
        {
            count = (int)RandomRange(group.Value.first.min_ships, group.Value.first.max_ships);
        }
        group.Value.first.num_ships = count;

        StdList<NpcShipInfo> ships = new();
        for (int i = 0; i < group.Value.first.num_ships; i++)
        {
            NpcShipInfo info = new();
            string nickname = info.nickname;
            get_ship_name(ref nickname, names);
            info.nickname = nickname;
            info.controller = client;
            info.position = spawn.Translation;
            info.orientation = spawn.Orientation;
            info.despawn_time = NPC_IN_WING;
            foreach (uint id in ids)
            {
                info.labels.push_back(id);
            }

            VectorSet<uint> choice;
            if (classes == null)
            {
                StdList<StdPair<VectorSet<uint>, float>>.Iterator pick = group.Value.first.choices.Pick();
                if (pick == group.Value.first.choices.end())
                {
                    info.Delete();
                    continue;
                }
                choice = pick.Value.first;
            }
            else
            {
                StdList<VectorSet<uint>>.Iterator it = classes.begin();
                Std.advance(ref it, i);
                choice = it.Value;
            }

            NpcShipArch? ship_arch = PickNpcShipArch((uint)faction, choice, -1);
            if (ship_arch == null)
            {
                info.Delete();
                continue;
            }

            NpcRepInfo rep = new();
            PickNpcGender((uint)faction, rep);
            if (CreateNpcName((uint)faction, new NpcNameInfo(), rep, true))
            {
                PickNpcLooks((uint)faction, rep.gender, info);
                ApplyNpcShipArch(info, ship_arch, in pilot, in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>());
                info.personality.job.scan_chance = 1.0f;
                CreateNpcRep(rep, ref info.rep.Out());
            }
            info.level = ship_arch.level;

            if (i == 0)
            {
                info.directives.CopyFrom(directives);
            }
            ships.push_back(info);
        }

        SystemPatrolPath? path = zone!.get_path();
        if (ships.empty() || path == null)
        {
            foreach (NpcShipInfo ship in ships)
            {
                ship.Delete();
            }
            return false;
        }
        StdVector<StdPair<uint, uint>> segments = new();
        path.get_zone_segments(zone.zone, segments);
        if (segments.empty())
        {
            foreach (NpcShipInfo ship in ships)
            {
                ship.Delete();
            }
            return false;
        }
        ref StdPair<uint, uint> segment = ref segments[RandomIndex(segments.size())];

        MetaBehaviorRoute route = new();
        route.patrol.path = path;
        route.patrol.path_direction = RandomIndex(2) != 0 ? 1 : -1;
        route.patrol.path_start = route.patrol.path_direction == 1 ? (int)segment.second : (int)segment.first;

        NpcShipInfo leader = ships.front();
        MetaBehaviorParams behavior = new MetaBehaviorParams(MB_PATROL_PATH, null);
        leader.behavior.Assign(behavior);
        ((IRefCounted)behavior).Release();
        behavior.route.CopyFrom(route);
        behavior.zone = new uint[] { zone.zone };
        SetNpcRoute(system, behavior.route, leader);

        FormUpShips(ships, group.Value.first.formation, spawn);
        system!.create_ships(ships, 0, null);
        foreach (NpcShipInfo ship in ships)
        {
            ship.Delete();
        }
        return true;
    }

    public override void spawn(bool now)
    {
        Pub.SpaceObj.DrainShields(target_lane);

        if (now)
        {
            base.spawn(true);
            return;
        }

        Vector position = default;
        Matrix3 orientation = new Matrix3();
        ship_counter = 0;
        Pub.SpaceObj.GetLocation(target_ship, ref position, ref orientation);

        weighted_list<Vector> choices = new();
        choices.CopyFrom(spawns);
        Matrix3 turn = new Matrix3();
        turn.SetYRotation(MathConstants.Pi);

        DirectiveList directives = new();
        ComPtr<NpcDelayDirective> directive = new();
        ref NpcDelayDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(NPC_DIRECTIVE_DELAY, ref created);
        slot = (NpcDelayDirective?)created;
        directive.ptr!.set_delay(25.0f);
        directive.ptr.op.fireWeapons = 1;
        directives.add(directive.ptr);

        Transform spawn_at = Transform.Identity;
        for (int i = 0; i < encounters; i++)
        {
            StdList<StdPair<Vector, float>>.Iterator it = choices.Pick();
            if (it == choices.end())
            {
                break;
            }
            spawn_at.Translation = position + orientation * it.Value.first;
            choices.erase(it);
            spawn_at.Orientation = turn * orientation;
            create_ships(spawn_at, -1, directives, null, null);
        }

        encounters = 0;

        directive.Dispose();
        directives.Delete();
    }
}

public partial class TLPzr
{
    public override bool handle_event(RandomEncounterParams? @params, int @event, object? data)
    {
        TLParams tl = (TLParams)@params!;
        bool start = false;

        if (@event == (int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED)
        {
            reset(@params);
        }
        else if (@event == (int)CONTROLLER_MSG_TRADELANE_ENTER)
        {
            TradelaneMessage message = (TradelaneMessage)data!;
            PlayerShip? ship = @params.player!.ship;
            if (spawned || ship == null || message.ship != ship.get_id())
            {
                return false;
            }

            TradeLaneRings rings = new();
            ref uint lane = ref tl.target_lane;
            if (lane == 0)
            {
                int roll = CRuntime.rand() * 101 / 0x8000;
                if (roll > tl.attack_chance)
                {
                    tl.attack_chance += 15;
                    return false;
                }

                tl.ring = message.ring1;
                tl.next_ring = message.ring2;
                @params.system = GetSystemInfo(message.system);
                @params.system!.get_trade_lane(tl.ring, rings);
                FindApproach(tl, rings);
                if (rings.empty())
                {
                    return false;
                }

                lane = RandomElement(ref rings).Value.ring;
                @params.target_ship = lane;
            }
            else
            {
                @params.target_ship = lane;
                tl.ring = message.ring1;
                tl.next_ring = message.ring2;
                @params.system = GetSystemInfo(message.system);
                @params.system!.get_trade_lane(lane, rings);
                FindApproach(tl, rings);
            }

            if (@params.spawns.empty())
            {
                int direction = tl.direction;
                @params.spawns.push_back(new StdPair<Vector, float>(new Vector(0.0f, 0.0f, (float)(3000 * direction)), 80.0f));
                @params.spawns.push_back(new StdPair<Vector, float>(new Vector(1250.0f, 0.0f, (float)(4000 * direction)), 2.5f));
                @params.spawns.push_back(new StdPair<Vector, float>(new Vector(-1250.0f, 0.0f, (float)(4000 * direction)), 2.5f));
                @params.spawns.push_back(new StdPair<Vector, float>(new Vector(2000.0f, 0.0f, (float)(5000 * direction)), 5.0f));
                @params.spawns.push_back(new StdPair<Vector, float>(new Vector(-2000.0f, 0.0f, (float)(5000 * direction)), 5.0f));
                @params.spawns.push_back(new StdPair<Vector, float>(new Vector(0.0f, 0.0f, (float)(6750 * direction)), 5.0f));
            }

            if (@params.pilot.IsEmpty())
            {
                @params.pilot = "pilot_0";
            }

            if (@params.encounters == 0)
            {
                if (@params.min_forms == 0)
                {
                    @params.min_forms = 1;
                }
                if (@params.max_forms == 0)
                {
                    @params.max_forms = 3;
                }
                @params.encounters = (int)RandomRange(@params.min_forms, @params.max_forms);
            }

            Vector position = default;
            Matrix3 orientation = new Matrix3();
            Pub.SpaceObj.GetLocation(lane, ref position, ref orientation);
            tl.zone = @params.system.find_smallest_zone(position);
            if (tl.zone == null)
            {
                return false;
            }

            if (@params.faction == -1)
            {
                weighted_vector<uint>? population = tl.zone.get_population();
                if (population == null)
                {
                    return false;
                }

                VectorSet<uint> factions = new();
                for (int i = 0; i < @params.encounters; i++)
                {
                    StdList<StdPair<RandomEncounterParams.ShipGroup, float>>.Iterator group = @params.groups.Pick();
                    if (group == @params.groups.end())
                    {
                        continue;
                    }
                    foreach (ref StdPair<VectorSet<uint>, float> choice in group.Value.first.choices)
                    {
                        VectorSet<uint> fliers = new();
                        GetFactionsWithClass(choice.first, fliers);
                        factions.insert(fliers.begin(), fliers.end());
                    }
                }

                StdList<StdPair<uint, float>> candidates = new();
                StdList<StdPair<uint, float>> hostile = new();
                FindZoneFactions(population, factions, candidates);
                FindHostileFactions(candidates, @params.player.get_rep(), hostile);
                if (hostile.empty())
                {
                    lane = 0;
                    return false;
                }

                @params.faction = (int)RandomElement(ref hostile).Value.first;
                foreach (ref StdPair<RandomEncounterParams.ShipGroup, float> group in @params.groups)
                {
                    weighted_list<VectorSet<uint>> choices = group.first.choices;
                    StdList<StdPair<VectorSet<uint>, float>>.Iterator choice = choices.begin();
                    while (choice != choices.end())
                    {
                        if (!HasShipClass((uint)@params.faction, choice.Value.first))
                        {
                            choice = choices.erase(choice);
                        }
                        else
                        {
                            ++choice;
                        }
                    }
                }
            }

            spawned = true;
        }
        else if (@event == (int)CONTROLLER_MSG_HEARTBEAT)
        {
            if (spawned)
            {
                uint ship = @params.player!.get_ship()!.get_id();
                float distance = GetDistanceSquared(tl.target_lane, ship);
                if (distance >= 0.0f && distance <= 10000.0f * 10000.0f)
                {
                    start = true;
                }
            }

            if (IsNullID(@params.target))
            {
                uint target = 0;
                if (@params.target_name.Length != 0)
                {
                    target = @params.system!.find_object_id(@params.target_name, @params.client);
                }
                if (target == 0)
                {
                    target = @params.player!.get_ship()!.get_id();
                }
                @params.target = target;
            }
        }
        else if (@event == (int)CONTROLLER_MSG_SYSTEM_ENTER)
        {
            if (tl.attack_chance <= 50)
            {
                tl.attack_chance = tl.attack_chance_read_in;
            }
        }

        return start;
    }

    public override void read(RandomEncounterParams? @params, INI_Reader ini)
    {
        TLParams tl = (TLParams)@params!;
        INI_Reader.State state = new();
        ini.get_state(state);

        if (ini.is_header("RandomEncounter") || ini.is_header("MsnRandEnc"))
        {
            while (ini.read_value())
            {
                if (ini.is_value("target_tradelane_name"))
                {
                    tl.target_lane = Pub.GetNicknameId(ini.get_value_string(0));
                }
                else if (ini.is_value("target_tradelane"))
                {
                    tl.target_lane = (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("target_ship_name"))
                {
                    @params.target_name = ini.get_value_string(0);
                }
                else if (ini.is_value("attacker_rep_name"))
                {
                    uint group = (uint)@params.faction;
                    Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(0));
                    @params.faction = (int)group;
                }
                else if (ini.is_value("attacker_rep"))
                {
                    @params.faction = ini.get_value_int(0);
                }
                else if (ini.is_value("pilot"))
                {
                    @params.pilot = ini.get_value_string(0);
                }
                else if (ini.is_value("pilot_id"))
                {
                    @params.pilot.id = (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("tl_attack_chance"))
                {
                    tl.attack_chance_read_in = ini.get_value_int(0);
                    tl.attack_chance = ini.get_value_int(0);
                }
                else if (ini.is_value("tl_attack_chance_read_in"))
                {
                    tl.attack_chance_read_in = ini.get_value_int(0);
                }
                else if (ini.is_value("formation") || ini.is_value("saved_formation"))
                {
                    RandomEncounterParams.ShipGroup group = new();
                    if (ini.is_value("formation"))
                    {
                        group.name = ini.get_value_string(0);
                        group.formation = FindFormation(CreateID(ini.get_value_string(0)));
                    }
                    else
                    {
                        group.name.id = (uint)ini.get_value_int(0);
                        group.formation = FindFormation((uint)ini.get_value_int(0));
                    }
                    group.weight = ini.get_value_float(1);
                    group.min_ships = ini.get_value_int(2);
                    group.max_ships = ini.get_value_int(3);

                    for (uint i = 4; !ini.is_value_empty(i); i += 2)
                    {
                        VectorSet<uint>? ship_class = FindShipClass(CreateID(ini.get_value_string(i)));
                        if (ship_class != null && !ship_class.empty() && !ini.is_value_empty(i + 1))
                        {
                            float weight = ini.get_value_float(i + 1);
                            VectorSet<uint> classes = new();
                            classes.CopyFrom(ship_class);
                            group.choices.push_back(new StdPair<VectorSet<uint>, float>(classes, weight));
                        }
                    }

                    @params.groups.push_back(new StdPair<RandomEncounterParams.ShipGroup, float>(group, group.weight));
                }
                else if (ini.is_value("orientation"))
                {
                    @params.spawn_angle = ini.get_value_float(0) * MathConstants.DegreesToRadians;
                    if (!ini.is_value_empty(1))
                    {
                        @params.spawn_distance = ini.get_value_float(1);
                    }
                }
                else if (ini.is_value("radius"))
                {
                    @params.empty_radius = FloatToInt(ini.get_value_float(0));
                }
                else if (ini.is_value("label"))
                {
                    @params.ids.push_back(CreateID(ini.get_value_string(0)));
                }
                else if (ini.is_value("num_forms"))
                {
                    @params.min_forms = ini.get_value_int(0);
                    @params.max_forms = ini.get_value_int(1);
                    @params.encounters = (int)RandomRange(@params.min_forms, @params.max_forms);
                }
            }
        }

        ini.set_state(state);
    }

    public override RandomEncounterParams? reset(RandomEncounterParams? @params)
    {
        TLParams tl = (TLParams)@params!;
        spawned = false;
        @params.target = 0;
        tl.attack_chance = tl.attack_chance_read_in;
        tl.target_lane = 0;
        return @params;
    }
}

internal static partial class TradelaneAttack_cpp
{
    internal static void FindApproach(TLParams? tl, TradeLaneRings rings)
    {
        for (StdVector<TradeLaneRing>.Iterator it = rings.begin(); it != rings.end(); ++it)
        {
            if (it.Value.ring != tl!.next_ring)
            {
                continue;
            }

            uint next = 0;
            uint prev = 0;
            Pub.SpaceObj.GetTradelaneNextAndPrev(it.Value.ring, ref next, ref prev);
            if (next == tl.ring)
            {
                tl.direction = -1;
                rings.erase(it, rings.end());
                if (!rings.empty())
                {
                    rings.erase(rings.begin());
                }
            }
            else
            {
                tl.direction = 1;
                rings.erase(rings.begin(), it);
                if (!rings.empty())
                {
                    rings.pop_back();
                }
            }
            return;
        }
    }
}
