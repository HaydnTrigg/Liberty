
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.IO;
using static System.FormattableString;
using static Liberty.Game.Content.MissionSave_cpp;

public partial class Mission
{

    public void save(TextWriter? file)
    {
        foreach (MissionFormation wing in stored_formations)
        {
            foreach (MissionShip ship in wing.ships)
            {
                WriteDirectives(file, ship.behavior.@object, ship.objectives);

                file!.WriteLine();
                file!.WriteLine("[MsnShipSave]");
                file!.WriteLine(Invariant($"nickname = {ship.nickname}"));
                file!.WriteLine(Invariant($"npc = {ship.npc_nickname.id}"));
                file!.WriteLine(Invariant($"random_name = {(ship.random_name ? 1 : 0)}"));
                file!.WriteLine(Invariant($"ol_priority = {ship.ol_priority}"));
                file!.WriteLine(Invariant($"jumper = {(ship.jumper ? 1 : 0)}"));
                file!.WriteLine(Invariant($"original_jump_flag = {(ship.original_jump_flag ? 1 : 0)}"));
                file!.WriteLine(Invariant($"hit_pts = {ship.hit_points}"));
                file!.WriteLine(Invariant($"radius = {ship.radius:F6}"));
                foreach (uint label in ship.labels)
                {
                    file!.WriteLine(Invariant($"label = {label}"));
                }
            }

            file!.WriteLine();
            file!.WriteLine("[MsnWingSave]");
            file!.WriteLine(Invariant($"nickname = {wing.nickname}"));
            if (IsNullID(wing.arrival_obj))
            {
                file!.WriteLine(Invariant($"position = {wing.transform.Translation.X:F6}, {wing.transform.Translation.Y:F6}, {wing.transform.Translation.Z:F6}"));
                WriteOrientation(file, wing.transform);
            }
            else
            {
                file!.WriteLine(Invariant($"arrival_obj = {wing.arrival_obj}"));
            }
            file!.WriteLine(Invariant($"formation = {wing.formation.id}"));

            foreach (MissionShip ship in wing.ships)
            {
                file!.WriteLine(Invariant($"ship = {ship.nickname}"));
            }
        }

        foreach (MissionStoredEncounter encounter in stored_encounters)
        {
            WriteDirectives(file, encounter.behavior, encounter.objectives);

            file!.WriteLine();
            file!.WriteLine("[MsnRandEncSave]");
            file!.WriteLine(Invariant($"rand_enc_owner = {encounter.owner.id}"));
            file!.WriteLine(Invariant($"position = {encounter.transform.Translation.X:F6}, {encounter.transform.Translation.Y:F6}, {encounter.transform.Translation.Z:F6}"));
            WriteOrientation(file, encounter.transform);
            file!.WriteLine(Invariant($"num_ships = {encounter.num_ships}"));
            file!.WriteLine(Invariant($"ol_priority = {encounter.ol_priority}"));

            foreach ((VectorSet<uint> classes, float _) in encounter.ship_types)
            {
                file!.Write("ship_type = ");
                foreach (uint ship_class in classes)
                {
                    file!.Write(Invariant($"{ship_class}, "));
                }
                file!.WriteLine("END");
            }

            file!.Write("names = ");
            foreach (string name in encounter.names)
            {
                file!.Write(Invariant($"{name}, "));
            }
            file!.WriteLine("END");
        }

        if (stored_solars.Count != 0)
        {
            file!.WriteLine();
            file!.WriteLine("[MsnSolarSave]");
        }
        foreach (string solar in stored_solars)
        {
            file!.WriteLine(Invariant($"solar_name = {solar}"));
        }

        if (marked_objects.Count != 0)
        {
            file!.WriteLine();
            file!.WriteLine("[MarkObj]");
        }
        foreach (string mark in marked_objects)
        {
            file!.WriteLine(Invariant($"name = {mark}"));
        }

        if (invulnerables.Count != 0)
        {
            file!.WriteLine();
            file!.WriteLine("[Invulnerables]");
        }
        foreach (MissionInvulnerable invulnerable in invulnerables)
        {
            file!.WriteLine(Invariant($"invulnerable = {invulnerable.name}, {invulnerable.max_hp_loss:F6}, {(invulnerable.allow_player_damage ? 1 : 0)}"));
        }

        if (decloaked_objects.Count != 0)
        {
            file!.WriteLine();
            file!.WriteLine("[Decloaked]");
        }
        foreach (string decloaked in decloaked_objects)
        {
            file!.WriteLine(Invariant($"decloaked= {decloaked}"));
        }

        if (vibes.Count != 0)
        {
            file!.WriteLine();
            file!.WriteLine("[MsnVibeInfo]");
            foreach (MissionVibe vibe in vibes)
            {
                string to = vibe.to.Length != 0 ? vibe.to : "empty";
                string from = vibe.from.Length != 0 ? vibe.from : "empty";
                file!.WriteLine(Invariant($"vibe = {from}, {to}, {(uint)vibe.from_rep}, {(uint)vibe.to_rep}, {vibe.attitude:F6}"));
            }
        }

        WriteObjectives(file, first_player()!.objectives);
    }

    public void load(INI_Reader ini)
    {
        ini.reset();

        List<MissionShip> ships = new();
        DirectiveList objectives = new();
        List<MetaBehaviorDef> behaviors = new();

        while (ini.read_header())
        {
            if (ini.is_header("RandomEncounter"))
            {
                read_random_encounter(ini);
            }
            else if (ini.is_header("MObjective"))
            {
                ID_String nickname = new();
                ReadObjList(ini, objectives, ref nickname);
            }
            else if (ini.is_header("MetaBehavior"))
            {
                ID_String nickname = new();
                ReadMetaBehaviorDefs(ini, behaviors, ref nickname);
            }
            else if (ini.is_header("MsnShipSave"))
            {
                MissionShip ship = new();

                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        ship.nickname = ini.get_value_string(0);
                    }
                    else if (ini.is_value("npc"))
                    {
                        ship.npc_nickname.id = (uint)ini.get_value_int(0);
                    }
                    else if (ini.is_value("random_name"))
                    {
                        ship.random_name = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("jumper"))
                    {
                        ship.jumper = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("original_jump_flag"))
                    {
                        ship.original_jump_flag = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("label"))
                    {
                        ship.labels.Add((uint)ini.get_value_int(0));
                    }
                    else if (ini.is_value("ol_priority"))
                    {
                        ship.ol_priority = ini.get_value_int(0);
                    }
                    else if (ini.is_value("hit_pts"))
                    {
                        ship.hit_points = ini.get_value_int(0);
                    }
                    else if (ini.is_value("radius"))
                    {
                        ship.radius = (float)ini.value_num(0);
                    }
                }

                ship.init_objectives.id = ID_LOCAL_OBJECTIVE;
                ship.objectives.CopyFrom(objectives);
                if (behaviors.Count != 0)
                {
                    ship.objectives.Clear();
                    ship.init_metabehavior.id = ID_LOCAL_OBJECTIVE;

                    using RefPtr<MetaBehavior> behavior = new();
                    CreateMetaBehavior(behaviors[0], behavior);
                    ship.behavior.CopyFrom(behavior.@object);
                }
                ships.Add(ship);
                objectives.Clear();
            }
            else if (ini.is_header("MsnRandEncSave"))
            {
                MissionStoredEncounter encounter = new();

                while (ini.read_value())
                {
                    if (ini.is_value("rand_enc_owner"))
                    {
                        encounter.owner.id = (uint)ini.get_value_int(0);
                    }
                    else if (ini.is_value("position"))
                    {
                        float z = (float)ini.value_num(2);
                        float y = (float)ini.value_num(1);
                        float x = (float)ini.value_num(0);
                        encounter.transform.Translation = new Vector(x, y, z);
                    }
                    else if (ini.is_value("ol_priority"))
                    {
                        encounter.ol_priority = ini.get_value_int(0);
                    }
                    else if (ini.is_value("orientation"))
                    {
                        encounter.transform.Orientation = ReadOrientation(ini);
                    }
                    else if (ini.is_value("num_ships"))
                    {
                        encounter.num_ships = ini.get_value_int(0);
                    }
                    else if (ini.is_value("ship_type"))
                    {
                        VectorSet<uint> classes = new();
                        for (int i = 0; i < 32 && string.CompareOrdinal(ini.get_value_string((uint)i), "END") != 0; i++)
                        {
                            classes.AddUnique((uint)ini.get_value_int((uint)i));
                        }
                        encounter.ship_types.Add((classes, 1.0f));
                    }
                    else if (ini.is_value("names"))
                    {
                        for (int i = 0; i < 32 && string.CompareOrdinal(ini.get_value_string((uint)i), "END") != 0; i++)
                        {
                            encounter.names.Add(CutText(ini.get_value_string((uint)i), MaxNicknameLength));
                        }
                    }
                }

                encounter.objectives.CopyFrom(objectives);
                stored_encounters.Add(encounter);
                objectives.Clear();
            }
            else if (ini.is_header("MsnWingSave"))
            {
                MissionFormation wing = new();

                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        wing.nickname = ini.get_value_string(0);
                    }
                    else if (ini.is_value("position"))
                    {
                        float z = (float)ini.value_num(2);
                        float y = (float)ini.value_num(1);
                        float x = (float)ini.value_num(0);
                        wing.transform.Translation = new Vector(x, y, z);
                    }
                    else if (ini.is_value("orientation"))
                    {
                        wing.transform.Orientation = ReadOrientation(ini);
                    }
                    else if (ini.is_value("arrival_obj"))
                    {
                        wing.arrival_obj = (uint)ini.get_value_int(0);
                    }
                    else if (ini.is_value("formation"))
                    {
                        wing.formation.id = (uint)ini.get_value_int(0);
                    }
                }

                wing.ships.Clear();
                foreach (MissionShip ship in ships)
                {
                    wing.ships.Add(ship.Clone());
                }
                foreach (MissionShip ship in ships)
                {
                    ship.Delete();
                }
                ships.Clear();
                stored_formations.Add(wing);
            }
            else if (ini.is_header("MsnSolarSave"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("solar_name"))
                    {
                        stored_solars.Add(CutText(ini.get_value_string(0), MaxNicknameLength));
                    }
                }
            }
            else if (ini.is_header("MarkObj"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("name"))
                    {
                        marked_objects.Add(CutText(ini.get_value_string(0), MaxNicknameLength));
                    }
                }
            }
            else if (ini.is_header("Invulnerables"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("invulnerable"))
                    {
                        bool allow_player_damage = ini.get_value_bool(2);
                        float value = (float)ini.value_num(1);
                        invulnerables.Add(new MissionInvulnerable(CutText(ini.get_indexed_value(0), MaxNicknameLength), value, allow_player_damage));
                    }
                }
            }
            else if (ini.is_header("Decloaked"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("decloaked"))
                    {
                        decloaked_objects.Add(CutText(ini.get_value_string(0), MaxNicknameLength));
                    }
                }
            }
            else if (ini.is_header("MsnVibeInfo"))
            {
                read_vibe_info(ini);
            }
        }

        behaviors.Clear();
        objectives.Clear();
        foreach (MissionShip ship in ships)
        {
            ship.Delete();
        }
    }

    public void read_random_encounter(INI_Reader ini)
    {
        string nickname = "";

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname = ini.get_value_string(0)!;
            }
            else if (ini.is_value("enabled"))
            {
                if (string.Equals(nickname, "RandomMission", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (MissionRandomEncounter encounter in random_encounters)
                {
                    if (string.Equals(encounter.name, nickname, StringComparison.OrdinalIgnoreCase))
                    {
                        encounter.enabled = ini.get_value_bool(0);
                        if (encounter.enabled)
                        {
                            encounter.ships_joined = 0;
                        }
                        else if (!ini.is_value_empty(1))
                        {
                            encounter.ships_joined = ini.get_value_int(1);
                        }
                    }
                }
            }
            else if (ini.is_value("encounter_type") && string.Equals(nickname, "RandomMission", StringComparison.OrdinalIgnoreCase))
            {
                string? type = ini.get_value_string(0);
                MissionRandomEncounter encounter = new();
                encounter.name = nickname;
                encounter.enabled = false;

                if (string.CompareOrdinal(type, "TL_Attack") == 0)
                {
                    encounter.@params = CreateEncounterParams("TLParams");
                    encounter.pzr = CreateEncounterPzr("TLPzr");
                    encounter.pzr!.read(encounter.@params, ini);
                }
                else if (string.CompareOrdinal(type, "SP_Attack") == 0)
                {
                    encounter.@params = CreateEncounterParams("SPParams");
                    encounter.pzr = CreateEncounterPzr("SPPzr");
                    encounter.pzr!.read(encounter.@params, ini);
                }

                if (encounter.@params != null)
                {
                    encounter.@params.client = id;
                    encounter.@params.player = owner_player;
                    random_encounters.Add(encounter);
                }
            }
        }
    }

    public void save_random_encounters(TextWriter? file)
    {
        foreach (MissionRandomEncounter encounter in random_encounters)
        {
            file!.WriteLine("[RandomEncounter]");
            file!.WriteLine(Invariant($"nickname = {encounter.name}"));
            file!.WriteLine(Invariant($"enabled = {(encounter.enabled ? 1 : 0)}, {encounter.ships_joined}"));
            encounter.@params!.dump(file);
            file!.WriteLine();
        }
    }

    public void store_objects()
    {
        foreach (MissionFormation stored in stored_formations)
        {
            stored.Delete();
        }
        stored_formations.Clear();
        foreach (MissionStoredEncounter stored in stored_encounters)
        {
            stored.Delete();
        }
        stored_encounters.Clear();
        stored_solars.Clear();

        Dictionary<int, List<NpcShip>> followers = new();
        List<int> leaders = new();

        SystemInfo? system = null;
        if (FindPlayer(owner_client) != null)
        {
            system = owner_player!.get_system();
        }

        foreach (KeyValuePair<uint, NpcShip?> it in npc_ships)
        {
            NpcShip npc = it.Value!;

            if (npc.has_label(ID_MISSION_RANDOM_ENCOUNTER))
            {
                foreach (MissionRandomEncounter wing in random_encounters)
                {
                    if (!npc.has_label(wing.id.id))
                    {
                        continue;
                    }

                    MissionStoredEncounter? record = stored_encounters.Find(stored => stored.leader == npc.get_leader_id());
                    bool found = record != null;
                    if (record == null)
                    {
                        record = new MissionStoredEncounter();
                        stored_encounters.Add(record);
                        record.owner = wing.id;
                        record.leader = npc.get_leader_id();
                        record.ol_priority = (int)npc.get_priority();
                        record.num_ships = 1;
                    }
                    else
                    {
                        record.num_ships++;
                    }

                    record.ship_types.Add((new VectorSet<uint>(npc.members), 1.0f));
                    record.names.Add(CutText(npc.nickname, MaxNicknameLength));

                    if (npc.formation_position == 0 || npc.leader == -1)
                    {
                        record.transform.Translation = npc.get_position();
                        record.transform.Orientation = npc.get_orientation();
                        if (found)
                        {
                            record.ol_priority = (int)npc.get_priority();
                        }

                        if (npc.behavior.@object != null)
                        {
                            record.behavior = npc.behavior.@object;
                            record.behavior.set_owner(null);
                        }
                        else
                        {
                            record.objectives.CopyFrom(npc.get_directives());
                        }
                    }
                    break;
                }
            }
            else if (npc.despawn_time == NPC_UNSET)
            {
                int leader = npc.leader;
                if (leader != -1)
                {
                    if (!followers.TryGetValue(leader, out List<NpcShip>? group))
                    {
                        group = new List<NpcShip>();
                        followers.Add(leader, group);
                        leaders.Add(leader);
                    }
                    group.Add(npc);
                    continue;
                }

                MissionFormation? source = find_formation(npc.nickname);
                if (source == null)
                {
                    continue;
                }

                stored_formations.Add(source.Clone());
                MissionFormation formation = stored_formations[^1];

                Formation? shape = npc.formation;
                if (shape != null)
                {
                    formation.formation = shape.id;
                }

                MissionShip record = find_msn_ship(npc.nickname)!;
                record.ol_priority = (int)npc.get_priority();
                record.hit_points = GetHitPoints(npc);

                SystemInfo? ship_system = npc.get_system();
                if (ship_system != null)
                {
                    if (system != null && ship_system.get_id() == system.get_id())
                    {
                        formation.transform.Translation = npc.get_position();
                        formation.transform.Orientation = npc.get_orientation();
                    }
                }
                else if (record.jumper)
                {
                    formation.arrival_obj = jump_gate;
                }

                foreach (MissionShip copied in formation.ships)
                {
                    copied.Delete();
                }
                formation.ships.Clear();
                record.hit_points = GetHitPoints(npc);
                formation.ships.Add(record.Clone());
                StoreShip(formation.ships[0], npc);
            }
        }

        foreach (int leader in leaders)
        {
            stored_formations.Add(new MissionFormation());
            MissionFormation formation = stored_formations[^1];

            MissionFormation? source = null;
            List<MissionShip> ships = new();

            foreach (NpcShip npc in followers[leader])
            {
                if (npc.has_label(ID_MISSION_RANDOM_ENCOUNTER))
                {
                    break;
                }

                MissionShip? record = find_msn_ship(npc.nickname);
                if (record == null)
                {
                    continue;
                }

                record.ol_priority = (int)npc.get_priority();
                record.hit_points = GetHitPoints(npc);

                if (npc.formation_position != 0 && npc.leader != -1)
                {
                    ships.Add(record.Clone());
                    continue;
                }

                source = find_formation(npc.nickname);
                if (source == null)
                {
                    break;
                }
                formation.CopyFrom(source);

                Formation? shape = npc.formation;
                if (shape != null)
                {
                    formation.formation = shape.id;
                }

                SystemInfo? ship_system = npc.get_system();
                if (ship_system != null)
                {
                    if (system != null && ship_system.get_id() == system.get_id())
                    {
                        formation.transform.Translation = npc.get_position();
                        formation.transform.Orientation = npc.get_orientation();
                    }
                }
                else if (record.jumper)
                {
                    formation.arrival_obj = jump_gate;
                }

                ships.Insert(0, record.Clone());
                StoreShip(ships[0], npc);
            }

            if (source != null)
            {
                foreach (MissionShip replaced in formation.ships)
                {
                    replaced.Delete();
                }
                formation.ships.Clear();
                foreach (MissionShip ship in ships)
                {
                    formation.ships.Add(ship.Clone());
                }
            }

            formation.ships.SortAsVisualCpp(new FormationPositionLess { mission = this }.Invoke);

            foreach (MissionShip ship in ships)
            {
                ship.Delete();
            }
        }

        foreach (MissionSolar solar in solars)
        {
            if (system != null && system.get_id() == solar.system && solar.state == 1)
            {
                stored_solars.Add(solar.name);
            }
        }

        make_vibes();
    }

    public void restore_objects(bool keep_hit_points)
    {
        foreach (MissionFormation wing in stored_formations)
        {
            if (!keep_hit_points)
            {
                foreach (MissionShip ship in wing.ships)
                {
                    ship.hit_points = -1;
                }
            }
            spawn_formation(wing);
        }

        foreach (MissionStoredEncounter encounter in stored_encounters)
        {
            foreach (MissionRandomEncounter wing in random_encounters)
            {
                if (encounter.owner.id == wing.id.id)
                {
                    wing.@params!.create_ships(encounter.transform, encounter.num_ships,
                        encounter.objectives.Clone(), encounter.ship_types, encounter.names,
                        (Pub.AI.DirectivePriority)encounter.ol_priority, 0);
                    break;
                }
            }
        }

        foreach (MissionFormation wing in stored_formations)
        {
            if (wing.ships.Count == 0)
            {
                continue;
            }

            MissionShip leader = wing.ships[0];
            NpcShip? ship = find_ship(leader.nickname);
            if (ship == null)
            {
                continue;
            }

            if (leader.behavior.@object != null)
            {
                ship.set_behavior(leader.behavior.@object, true, true);
            }
            else
            {
                ship.set_directives(leader.objectives, ship.get_priority());
            }
        }

        foreach (MissionFormation stored in stored_formations)
        {
            stored.Delete();
        }
        stored_formations.Clear();
        foreach (MissionStoredEncounter stored in stored_encounters)
        {
            stored.Delete();
        }
        stored_encounters.Clear();
    }
}

internal static partial class MissionSave_cpp
{
    internal static void WriteOrientation(TextWriter? file, in Transform transform)
    {
        Matrix3 orientation = transform.Orientation;
        file!.WriteLine(Invariant($"orientation = {orientation.M00:F6},{orientation.M01:F6},{orientation.M02:F6}, {orientation.M10:F6},{orientation.M11:F6},{orientation.M12:F6}, {orientation.M20:F6},{orientation.M21:F6},{orientation.M22:F6}"));
    }

    internal static Matrix3 ReadOrientation(INI_Reader ini)
    {
        Matrix3 orientation = default;
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                orientation[row, column] = (float)ini.value_num((uint)(row * 3 + column));
            }
        }
        return orientation;
    }

    internal static void WriteDirectives(TextWriter? file, MetaBehavior? behavior, DirectiveList objectives)
    {
        if (behavior != null)
        {
            file!.WriteLine();
            file!.WriteLine("[MetaBehavior]");
            file!.Write(((GuideBehavior)behavior).line);
        }
        else if (objectives.Count != 0)
        {
            file!.WriteLine();
            file!.WriteLine("[MObjective]");
            foreach (NpcDirective? directive in objectives)
            {
                directive!.dump(file);
            }
        }
    }

    internal static void StoreShip(MissionShip record, NpcShip? npc)
    {
        if (npc!.behavior.@object != null)
        {
            record.behavior.CopyFrom(npc.behavior.@object);
            npc.behavior.@object.set_owner(null);
        }
        else
        {
            record.init_objectives.id = ID_LOCAL_OBJECTIVE;
            record.objectives.CopyFrom(npc.get_directives());
        }
    }

    internal static int GetHitPoints(NpcShip? npc)
    {
        float health = 0.0f;
        float max_health = 0.0f;
        Pub.SpaceObj.GetHealth(npc!.get_id(), ref health, ref max_health);
        return FloatToInt(health);
    }

    public partial class FormationPositionLess
    {
        public bool Invoke(MissionShip a, MissionShip b)
        {
            NpcShip? first = mission!.find_ship(a.nickname);
            NpcShip? second = mission.find_ship(b.nickname);
            if (first == null || second == null)
            {
                return false;
            }
            return first.get_formation_position() < second.get_formation_position();
        }

        public Mission? mission;
    }
}
