
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Liberty.Files.Ini;
using static System.FormattableString;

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

    public override void dump(TextWriter? file)
    {
        file!.WriteLine("encounter_type = SP_Attack");

        if (activation == 2)
        {
            file!.WriteLine(Invariant($"activation_type = time, {time_min:F6}, {time_max:F6}"));
        }
        else if (activation == 1)
        {
            file!.WriteLine(Invariant($"activation_type = location, {location.X:F6}, {location.Y:F6}, {location.Z:F6}, {location_radius}"));
        }
        else
        {
            file!.WriteLine(Invariant($"activation_type = time_cumulative, {time:F6}"));
        }

        if (target_name.Length != 0)
        {
            file!.WriteLine(Invariant($"target_ship_name = {target_name}"));
        }

        foreach ((RandomEncounterParams.ShipGroup group, float _) in groups)
        {
            file!.Write(Invariant($"formation = {group.name.get_string()}, {group.weight:F6}, {group.min_ships}, {group.max_ships}"));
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

        foreach ((Vector spawn, float _) in spawns)
        {
            file!.WriteLine(Invariant($"formation_position = {spawn.X:F6}, {spawn.Y:F6}, {spawn.Z:F6}"));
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
            if (!Pub.SpaceObj.GetLocation(@params.target, ref position, ref orientation) ||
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

        if (@params.spawns.Count == 0)
        {
            @params.spawns.Add((new Vector(0.0f, (float)RandomRange(0, 200), -3000.0f), 80.0f));
            @params.spawns.Add((new Vector(2000.0f, (float)RandomRange(0, 200), -3500.0f), 2.5f));
            @params.spawns.Add((new Vector(-2000.0f, (float)RandomRange(0, 200), -3500.0f), 2.5f));
        }

        if (@params.faction == -1)
        {
            VectorSet<uint> factions = new();
            foreach ((RandomEncounterParams.ShipGroup group, float _) in @params.groups)
            {
                foreach ((VectorSet<uint> classes, float _) in group.choices)
                {
                    VectorSet<uint> fliers = new();
                    GetFactionsWithClass(classes, fliers);
                    foreach (uint faction in fliers)
                    {
                        if (!factions.Contains(faction))
                        {
                            factions.Add(faction);
                        }
                    }
                }
            }

            List<(uint faction, float weight)> candidates = new();
            FindZoneFactions(population, factions, candidates);

            List<(uint faction, float weight)> hostile = new();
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

            if (hostile.Count == 0)
            {
                return false;
            }

            @params.faction = (int)hostile[RandomElementIndex(hostile)].faction;
            foreach ((RandomEncounterParams.ShipGroup group, float _) in @params.groups)
            {
                group.choices.RemoveAll(choice => !HasShipClass((uint)@params.faction, choice.Value));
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
                    @params.ids.Add(CreateID(ini.get_value_string(0)));
                }
                else if (ini.is_value("activation_type"))
                {
                    string? type = ini.get_value_string(0);
                    if (string.Equals(type, "location", StringComparison.OrdinalIgnoreCase))
                    {
                        if (sp.activation == 0)
                        {
                            sp.location.X = (float)ini.value_num(1);
                            sp.location.Y = (float)ini.value_num(2);
                            sp.location.Z = (float)ini.value_num(3);
                            double radius = ini.value_num(4);
                            sp.location_radius = CNumbers.LegacyFtol(radius * radius);
                            sp.activation = 1;
                        }
                    }
                    else if (string.Equals(type, "time", StringComparison.OrdinalIgnoreCase) && sp.activation == 0)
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
                        string name = CutText(ini.get_value_string(i), MaxLongNameLength);
                        VectorSet<uint>? ship_class = FindShipClass(CreateID(name));
                        if (ship_class != null && ship_class.Count != 0)
                        {
                            float weight = (float)ini.value_num(i + 1);
                            group.choices.Add((new VectorSet<uint>(ship_class), weight));
                        }
                    }

                    @params.groups.Add((group, group.weight));
                }
                else if (ini.is_value("formation_position"))
                {
                    Vector position = default;
                    position.X = (float)ini.value_num(0);
                    position.Y = (float)ini.value_num(1);
                    position.Z = (float)ini.value_num(2);
                    @params.spawns.Add((position, 1.0f));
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
                    @params.flags = CNumbers.LegacyAtoi(Encoding.Latin1.GetBytes(value)) == 0 ? Pub.GetNicknameId(value) : (uint)ini.get_value_int(0);
                }
            }
        }

        ini.set_state(state);
    }

    public override void reset(RandomEncounterParams? @params)
    {
        @params.target = 0;
        ((SPParams)@params).time = 0.0f;
        elapsed = 0.0f;
    }
}
