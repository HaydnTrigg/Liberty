
namespace Liberty.Game.Content;
using static Liberty.Game.Content.RandomEncounterSave_cpp;

public partial class SPParams
{
    public SPParams()
    {
        activation = 0;
        location = new Vector(0.0f, 0.0f, 0.0f);
        location_radius = 2500 * 2500;
        time_max = 300.0f;
        time_min = 180.0f;
        time = 0.0f;
        zone = null;
    }

    public override void dump(CFile? file)
    {
        CFile.fprintf(file!, "encounter_type = %s\n", "SP_Attack");

        if (activation == 2)
        {
            CFile.fprintf(file!, "activation_type = time, %f, %f\n", time_min, time_max);
        }
        else if (activation == 1)
        {
            CFile.fprintf(file!, "activation_type = location, %f, %f, %f, %d\n", location.X, location.Y, location.Z,
                location_radius);
        }
        else
        {
            CFile.fprintf(file!, "activation_type = time_cumulative, %f\n", time);
        }

        if (target_name.Length != 0)
        {
            CFile.fprintf(file!, "target_ship_name = %s\n", target_name);
        }

        foreach (ref StdPair<RandomEncounterParams.ShipGroup, float> group in groups)
        {
            CFile.fprintf(file!, "formation = %s, %f, %d, %d", group.first.name.get_string(), group.first.weight,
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

        foreach (ref StdPair<Vector, float> spawn in spawns)
        {
            CFile.fprintf(file!, "formation_position = %f, %f, %f\n", spawn.first.X, spawn.first.Y, spawn.first.Z);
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
}

public partial class SPPzr
{
    public override bool handle_event(RandomEncounterParams? @params, int @event, object? data)
    {
        SPParams sp = (SPParams)@params;

        if (@event == (int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED)
        {
            reset(@params);
            return false;
        }
        if (@event != (int)CONTROLLER_MSG_HEARTBEAT || @params.player == null)
        {
            return false;
        }

        PlayerShip? ship = @params.player.get_ship();
        SystemInfo? system = @params.player.get_system();
        if (ship == null || system == null || ship.in_trade_lane())
        {
            return false;
        }

        @params.system = system;
        if ((@params.target & 0x3FFFFFFF) == 0)
        {
            uint target = 0;
            if (@params.target_name.Length != 0)
            {
                target = @params.system.find_object_id(@params.target_name, @params.client);
            }
            if (target == 0)
            {
                target = ship.get_id();
            }
            @params.target = target;
            @params.target_ship = target;
        }

        if (sp.activation == 0)
        {
            sp.activation = 2;
        }

        bool start = false;
        if (sp.activation == 2)
        {
            if (sp.time == 0.0f)
            {
                sp.time = (float)RandomRange(FloatToInt(sp.time_min), FloatToInt(sp.time_max));
            }

            if (elapsed >= sp.time)
            {
                sp.time = 0.0f;
                elapsed = 0.0f;
                start = true;
            }
            else
            {
                elapsed += (float)data!;
            }
        }
        else if (sp.activation == 1)
        {
            if (GetDistanceSquared(@params.target, sp.location) <= sp.location_radius)
            {
                start = true;
            }
        }

        weighted_vector<uint>? population = null;
        if (@params.faction == -1)
        {
            Vector position = default;
            Matrix3 orientation = new Matrix3();
            if (Pub.SpaceObj.GetLocation(@params.target, ref position, ref orientation) != 0 ||
                (sp.zone = @params.system.find_smallest_zone(position)) == null ||
                (population = sp.zone.get_population()) == null)
            {
                start = false;
            }
        }

        if (!start)
        {
            return false;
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

        if (@params.spawns.empty())
        {
            @params.spawns.push_back(new StdPair<Vector, float>(
                new Vector(0.0f, (float)RandomRange(0, 200), -3000.0f), 80.0f));
            @params.spawns.push_back(new StdPair<Vector, float>(
                new Vector(2000.0f, (float)RandomRange(0, 200), -3500.0f), 2.5f));
            @params.spawns.push_back(new StdPair<Vector, float>(
                new Vector(-2000.0f, (float)RandomRange(0, 200), -3500.0f), 2.5f));
        }

        if (@params.faction == -1)
        {
            VectorSet<uint> factions = new();
            foreach (ref StdPair<RandomEncounterParams.ShipGroup, float> group in @params.groups)
            {
                foreach (ref StdPair<VectorSet<uint>, float> choice in group.first.choices)
                {
                    VectorSet<uint> fliers = new();
                    GetFactionsWithClass(choice.first, fliers);
                    foreach (uint faction in fliers)
                    {
                        if (!factions.contains(faction))
                        {
                            factions.push_back(faction);
                        }
                    }
                }
            }

            StdList<StdPair<uint, float>> candidates = new();
            FindZoneFactions(population, factions, candidates);

            StdList<StdPair<uint, float>> hostile = new();
            if (ship.get_id() == @params.target)
            {
                FindHostileFactions(candidates, @params.player.get_rep(), hostile);
            }
            else
            {
                int rep = 0;
                Pub.SpaceObj.GetRep(@params.target, ref rep);
                FindHostileFactions(candidates, rep, hostile);
            }

            if (hostile.empty())
            {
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

        return true;
    }

    public override void read(RandomEncounterParams? @params, INI_Reader ini)
    {
        SPParams sp = (SPParams)@params;
        INI_Reader.State state = new();
        ini.get_state(state);

        if (ini.is_header("RandomEncounter") || ini.is_header("MsnRandEnc"))
        {
            while (ini.read_value())
            {
                if (ini.is_value("label"))
                {
                    @params.ids.push_back(CreateID(ini.get_value_string(0)));
                }
                else if (ini.is_value("activation_type"))
                {
                    string? type = ini.get_value_string(0);
                    if (CRuntime.StrICmp(type, "location") == 0)
                    {
                        if (sp.activation == 0)
                        {
                            sp.location.X = (float)ini.value_num(1);
                            sp.location.Y = (float)ini.value_num(2);
                            sp.location.Z = (float)ini.value_num(3);
                            double radius = ini.value_num(4);
                            sp.location_radius = CRuntime.LegacyFtol(radius * radius);
                            sp.activation = 1;
                        }
                    }
                    else if (CRuntime.StrICmp(type, "time") == 0 && sp.activation == 0)
                    {
                        sp.time_min = (float)ini.value_num(1);
                        sp.time_max = (float)ini.value_num(2);
                        sp.time = (float)(
                            RandomRange(FloatToInt(sp.time_min), FloatToInt(sp.time_max)));
                        sp.activation = 2;
                    }
                }
                else if (ini.is_value("target_ship_name"))
                {
                    @params.target_name = ini.get_value_string(0);
                }
                else if (ini.is_value("formation"))
                {
                    RandomEncounterParams.ShipGroup group = new();
                    group.name = ini.get_value_string(0);
                    group.formation = FindFormation(CreateID(ini.get_value_string(0)));
                    group.weight = (float)ini.value_num(1);
                    group.min_ships = ini.get_value_int(2);
                    group.max_ships = ini.get_value_int(3);

                    for (uint i = 4; !ini.is_value_empty(i); i += 2)
                    {
                        string name = Text.Fit(ini.get_value_string(i), 63);
                        VectorSet<uint>? ship_class = FindShipClass(CreateID(name));
                        if (ship_class != null && !ship_class.empty())
                        {
                            float weight = (float)ini.value_num(i + 1);
                            VectorSet<uint> classes = new();
                            classes.CopyFrom(ship_class);
                            group.choices.push_back(new StdPair<VectorSet<uint>, float>(classes, weight));
                        }
                    }

                    @params.groups.push_back(new StdPair<RandomEncounterParams.ShipGroup, float>(group, group.weight));
                }
                else if (ini.is_value("formation_position"))
                {
                    Vector position = default;
                    position.X = (float)ini.value_num(0);
                    position.Y = (float)ini.value_num(1);
                    position.Z = (float)ini.value_num(2);
                    @params.spawns.push_back(new StdPair<Vector, float>(position, 1.0f));
                }
                else if (ini.is_value("orientation"))
                {
                    @params.spawn_angle = (float)ini.value_num(0) * MathConstants.DegreesToRadians;
                    if (!ini.is_value_empty(1))
                    {
                        @params.spawn_distance = (float)ini.value_num(1);
                    }
                }
                else if (ini.is_value("radius"))
                {
                    @params.empty_radius = DoubleToInt(ini.value_num(0));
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
                else if (ini.is_value("num_forms"))
                {
                    @params.min_forms = ini.get_value_int(0);
                    @params.max_forms = ini.get_value_int(1);
                    @params.encounters = (int)RandomRange(@params.min_forms, @params.max_forms);
                }
                else if (ini.is_value("arrival_obj"))
                {
                    string? value = ini.get_value_string(0);
                    @params.flags = CRuntime.LegacyAtoi(value) == 0 ? Pub.GetNicknameId(value) : (uint)ini.get_value_int(0);
                }
            }
        }

        ini.set_state(state);
    }

    public override RandomEncounterParams? reset(RandomEncounterParams? @params)
    {
        @params.target = 0;
        ((SPParams)@params).time = 0.0f;
        elapsed = 0.0f;
        return @params;
    }
}

internal static partial class RandomEncounterSave_cpp
{
}
