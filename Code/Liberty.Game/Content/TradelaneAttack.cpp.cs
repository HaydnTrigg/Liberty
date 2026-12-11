
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;
using static System.FormattableString;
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

    public override void dump(TextWriter? file)
    {
        file!.WriteLine("encounter_type = TL_Attack");
        file!.WriteLine(Invariant($"tl_attack_chance = {attack_chance}"));
        file!.WriteLine(Invariant($"tl_attack_chance_read_in = {attack_chance_read_in}"));

        foreach ((RandomEncounterParams.ShipGroup group, float _) in groups)
        {
            file!.Write(Invariant($"saved_formation = {group.name.id}, {group.weight:F6}, {group.min_ships}, {group.max_ships}"));
            foreach ((VectorSet<uint> classes, float weight) in group.choices)
            {
                ID_String ship_class = new();
                PickShipClass(ref ship_class, classes);
                file!.Write(Invariant($", {ship_class.id}, {weight:F6}"));
            }
            file!.WriteLine();
        }

        if (min_forms != 0)
        {
            if (max_forms == 0)
            {
                max_forms = groups.Count;
            }
            file!.WriteLine(Invariant($"num_forms = {min_forms}, {max_forms}"));
        }

        if (target_lane != 0)
        {
            file!.WriteLine(Invariant($"target_tradelane = {target_lane}"));
        }

        if (target_name.Length != 0)
        {
            file!.WriteLine(Invariant($"target_ship_name = {target_name}"));
        }

        if (faction != -1)
        {
            file!.WriteLine(Invariant($"attacker_rep = {faction}"));
        }

        if (pilot.id != 0)
        {
            file!.WriteLine(Invariant($"pilot_id = {pilot.id}"));
        }
    }

    public void create_ships(in Transform spawn, int count, DirectiveList directives, List<VectorSet<uint>>? classes, List<string>? names)
    {
        int picked = groups.Pick();
        if (picked == -1)
        {
            return;
        }
        RandomEncounterParams.ShipGroup group = groups[picked].Value;
        if (count == -1)
        {
            count = (int)RandomRange(group.min_ships, group.max_ships);
        }
        group.num_ships = count;

        List<NpcShipInfo> ships = new();
        for (int i = 0; i < group.num_ships; i++)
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
                info.labels.Add(id);
            }

            VectorSet<uint> choice;
            if (classes == null)
            {
                int pick = group.choices.Pick();
                if (pick == -1)
                {
                    info.Delete();
                    continue;
                }
                choice = group.choices[pick].Value;
            }
            else
            {
                choice = classes[i];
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
                ApplyNpcShipArch(info, ship_arch, pilot, null);
                info.personality.job.scan_chance = 1.0f;
                info.rep.release();
                CreateNpcRep(rep, ref info.rep.@object);
            }
            info.level = ship_arch.level;

            if (i == 0)
            {
                info.directives.CopyFrom(directives);
            }
            ships.Add(info);
        }

        SystemPatrolPath? path = zone!.get_path();
        if (ships.Count == 0 || path == null)
        {
            foreach (NpcShipInfo ship in ships)
            {
                ship.Delete();
            }
            return;
        }
        List<(uint start, uint end)> segments = new();
        path.get_zone_segments(zone.zone, segments);
        if (segments.Count == 0)
        {
            foreach (NpcShipInfo ship in ships)
            {
                ship.Delete();
            }
            return;
        }
        (uint start, uint end) segment = segments[RandomIndex(segments.Count)];

        MetaBehaviorRoute route = new();
        route.patrol.path = path;
        route.patrol.path_direction = RandomIndex(2) != 0 ? 1 : -1;
        route.patrol.path_start = route.patrol.path_direction == 1 ? (int)segment.end : (int)segment.start;

        NpcShipInfo leader = ships[0];
        MetaBehaviorParams behavior = new MetaBehaviorParams(MB_PATROL_PATH, null);
        leader.behavior = behavior;
        behavior.route.CopyFrom(route);
        behavior.zone = new uint[] { zone.zone };
        SetNpcRoute(system, behavior.route, leader);

        FormUpShips(ships, group.formation, spawn);
        system!.create_ships(ships, 0, null);
        foreach (NpcShipInfo ship in ships)
        {
            ship.Delete();
        }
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
        choices.AddRange(spawns);
        Matrix3 turn = new Matrix3();
        turn.SetYRotation(MathConstants.Pi);

        DirectiveList directives = new();
        NpcDelayDirective? directive = (NpcDelayDirective?)CreateDirective(NPC_DIRECTIVE_DELAY);
        directive.set_delay(25.0f);
        directive.op.fireWeapons = 1;
        directives.Add(directive);

        Transform spawn_at = Transform.Identity;
        for (int i = 0; i < encounters; i++)
        {
            int it = choices.Pick();
            if (it == -1)
            {
                break;
            }
            spawn_at.Translation = position + orientation * choices[it].Value;
            choices.RemoveAt(it);
            spawn_at.Orientation = turn * orientation;
            create_ships(spawn_at, -1, directives, null, null);
        }

        encounters = 0;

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
                int roll = GameRandom.Next(101);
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
                if (rings.Count == 0)
                {
                    return false;
                }

                lane = rings[RandomElementIndex(rings)].ring;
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

            if (@params.spawns.Count == 0)
            {
                int direction = tl.direction;
                @params.spawns.Add((new Vector(0.0f, 0.0f, (float)(3000 * direction)), 80.0f));
                @params.spawns.Add((new Vector(1250.0f, 0.0f, (float)(4000 * direction)), 2.5f));
                @params.spawns.Add((new Vector(-1250.0f, 0.0f, (float)(4000 * direction)), 2.5f));
                @params.spawns.Add((new Vector(2000.0f, 0.0f, (float)(5000 * direction)), 5.0f));
                @params.spawns.Add((new Vector(-2000.0f, 0.0f, (float)(5000 * direction)), 5.0f));
                @params.spawns.Add((new Vector(0.0f, 0.0f, (float)(6750 * direction)), 5.0f));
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
                    int group = @params.groups.Pick();
                    if (group == -1)
                    {
                        continue;
                    }
                    foreach ((VectorSet<uint> classes, float _) in @params.groups[group].Value.choices)
                    {
                        VectorSet<uint> fliers = new();
                        GetFactionsWithClass(classes, fliers);
                        factions.AddUnique(fliers);
                    }
                }

                List<(uint faction, float weight)> candidates = new();
                List<(uint faction, float weight)> hostile = new();
                FindZoneFactions(population, factions, candidates);
                FindHostileFactions(candidates, @params.player.get_rep(), hostile);
                if (hostile.Count == 0)
                {
                    lane = 0;
                    return false;
                }

                @params.faction = (int)hostile[RandomElementIndex(hostile)].faction;
                foreach ((RandomEncounterParams.ShipGroup group, float _) in @params.groups)
                {
                    group.choices.RemoveAll(choice => !HasShipClass((uint)@params.faction, choice.Value));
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
                        if (ship_class != null && ship_class.Count != 0 && !ini.is_value_empty(i + 1))
                        {
                            float weight = ini.get_value_float(i + 1);
                            group.choices.Add((new VectorSet<uint>(ship_class), weight));
                        }
                    }

                    @params.groups.Add((group, group.weight));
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
                    @params.ids.Add(CreateID(ini.get_value_string(0)));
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

    public override void reset(RandomEncounterParams? @params)
    {
        TLParams tl = (TLParams)@params!;
        spawned = false;
        @params.target = 0;
        tl.attack_chance = tl.attack_chance_read_in;
        tl.target_lane = 0;
    }
}

internal static partial class TradelaneAttack_cpp
{
    internal static void FindApproach(TLParams? tl, TradeLaneRings rings)
    {
        for (int index = 0; index < rings.Count; index++)
        {
            if (rings[index].ring != tl!.next_ring)
            {
                continue;
            }

            uint next = 0;
            uint prev = 0;
            Pub.SpaceObj.GetTradelaneNextAndPrev(rings[index].ring, ref next, ref prev);
            if (next == tl.ring)
            {
                tl.direction = -1;
                rings.RemoveRange(index, rings.Count - index);
                if (rings.Count > 0)
                {
                    rings.RemoveAt(0);
                }
            }
            else
            {
                tl.direction = 1;
                rings.RemoveRange(0, index);
                if (rings.Count > 0)
                {
                    rings.RemoveAt(rings.Count - 1);
                }
            }
            return;
        }
    }
}
