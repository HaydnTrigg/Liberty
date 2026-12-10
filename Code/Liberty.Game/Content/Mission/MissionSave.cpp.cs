
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionSave_cpp;

public partial class Mission
{

    public void save(CFile? file)
    {
        foreach (MissionFormation wing in stored_formations)
        {
            foreach (MissionShip ship in wing.ships)
            {
                WriteDirectives(file, ship.behavior.@object, ship.objectives);

                CFile.fprintf(file!, "\n[MsnShipSave]\n");
                CFile.fprintf(file!, "nickname = %s\n", ship.nickname);
                CFile.fprintf(file!, "npc = %u\n", ship.npc_nickname.id);
                CFile.fprintf(file!, "random_name = %d\n", ship.random_name ? 1 : 0);
                CFile.fprintf(file!, "ol_priority = %d\n", ship.ol_priority);
                CFile.fprintf(file!, "jumper = %d\n", ship.jumper ? 1 : 0);
                CFile.fprintf(file!, "original_jump_flag = %d\n", ship.original_jump_flag ? 1 : 0);
                CFile.fprintf(file!, "hit_pts = %d\n", ship.hit_points);
                CFile.fprintf(file!, "radius = %f\n", ship.radius);
                foreach (uint label in ship.labels)
                {
                    CFile.fprintf(file!, "label = %u\n", label);
                }
            }

            CFile.fprintf(file!, "\n[MsnWingSave]\n");
            CFile.fprintf(file!, "nickname = %s\n", wing.nickname);
            if (IsNullID(wing.arrival_obj))
            {
                CFile.fprintf(file!, "position = %f, %f, %f\n", wing.transform.Translation.X, wing.transform.Translation.Y,
                    wing.transform.Translation.Z);
                WriteOrientation(file, wing.transform);
            }
            else
            {
                CFile.fprintf(file!, "arrival_obj = %u\n", wing.arrival_obj);
            }
            CFile.fprintf(file!, "formation = %u\n", wing.formation.id);

            foreach (MissionShip ship in wing.ships)
            {
                CFile.fprintf(file!, "ship = %s\n", ship.nickname);
            }
        }

        foreach (MissionStoredEncounter encounter in stored_encounters)
        {
            WriteDirectives(file, encounter.behavior, encounter.objectives);

            CFile.fprintf(file!, "\n[MsnRandEncSave]\n");
            CFile.fprintf(file!, "rand_enc_owner = %u\n", encounter.owner.id);
            CFile.fprintf(file!, "position = %f, %f, %f\n", encounter.transform.Translation.X, encounter.transform.Translation.Y,
                encounter.transform.Translation.Z);
            WriteOrientation(file, encounter.transform);
            CFile.fprintf(file!, "num_ships = %d\n", encounter.num_ships);
            CFile.fprintf(file!, "ol_priority = %d\n", encounter.ol_priority);
            CFile.fprintf(file!, "hit_pts = %d\n", encounter.hit_pts);

            foreach (StdPair<VectorSet<uint>, float> type in encounter.ship_types)
            {
                CFile.fprintf(file!, "ship_type = ");
                foreach (uint ship_class in type.first)
                {
                    CFile.fprintf(file!, "%u, ", ship_class);
                }
                CFile.fprintf(file!, "END\n");
            }

            CFile.fprintf(file!, "names = ");
            foreach (string name in encounter.names)
            {
                CFile.fprintf(file!, "%s, ", name);
            }
            CFile.fprintf(file!, "END\n");
        }

        if (!stored_solars.empty())
        {
            CFile.fprintf(file!, "\n[MsnSolarSave]\n");
        }
        foreach (string solar in stored_solars)
        {
            CFile.fprintf(file!, "solar_name = %s\n", solar);
        }

        if (!marked_objects.empty())
        {
            CFile.fprintf(file!, "\n[MarkObj]\n");
        }
        foreach (string mark in marked_objects)
        {
            CFile.fprintf(file!, "name = %s\n", mark);
        }

        if (!invulnerables.empty())
        {
            CFile.fprintf(file!, "\n[Invulnerables]\n");
        }
        foreach (MissionInvulnerable invulnerable in invulnerables)
        {
            CFile.fprintf(file!, "invulnerable = %s, %f, %d\n", invulnerable.name, invulnerable.max_hp_loss,
                invulnerable.allow_player_damage ? 1 : 0);
        }

        if (!decloaked_objects.empty())
        {
            CFile.fprintf(file!, "\n[Decloaked]\n");
        }
        foreach (string decloaked in decloaked_objects)
        {
            CFile.fprintf(file!, "decloaked= %s\n", decloaked);
        }

        if (!vibes.empty())
        {
            CFile.fprintf(file!, "\n[MsnVibeInfo]\n");
            foreach (MissionVibe vibe in vibes)
            {
                string to = vibe.to.Length != 0 ? vibe.to : "empty";
                string from = vibe.from.Length != 0 ? vibe.from : "empty";
                CFile.fprintf(file!, "vibe = %s, %s, %u, %u, %f\n", from, to, vibe.from_rep, vibe.to_rep, vibe.attitude);
            }
        }

        WriteObjectives(file, first_player()!.objectives);
    }

    public void load(INI_Reader ini)
    {
        ini.reset();

        StdVector<MissionShip> ships = new(() => new MissionShip());
        RefList objectives = new();
        RefList behaviors = new();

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
                        ship.labels.push_back((uint)ini.get_value_int(0));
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
                if (!behaviors.items.empty())
                {
                    ship.objectives.release_all();
                    ship.init_metabehavior.id = ID_LOCAL_OBJECTIVE;

                    using global::Liberty.Game.Runtime.ComPtr<MetaBehavior> behavior = new();
                    CreateMetaBehavior((MetaBehaviorInfo?)behaviors.items.front(), behavior);
                    ship.behavior.CopyFrom(behavior.ptr);
                }
                ships.push_back(ship);
                objectives.release_all();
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
                    else if (ini.is_value("hit_pts"))
                    {
                        encounter.hit_pts = ini.get_value_int(0);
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
                            classes.insert((uint)ini.get_value_int((uint)i));
                        }
                        encounter.ship_types.push_back(new StdPair<VectorSet<uint>, float>(classes, 1.0f));
                    }
                    else if (ini.is_value("names"))
                    {
                        for (int i = 0; i < 32 && string.CompareOrdinal(ini.get_value_string((uint)i), "END") != 0; i++)
                        {
                            encounter.names.push_back(Text.Fit(ini.get_value_string((uint)i), 47));
                        }
                    }
                }

                encounter.objectives.CopyFrom(objectives);
                stored_encounters.push_back(encounter);
                objectives.release_all();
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

                wing.ships.CopyFromDeep(ships);
                foreach (MissionShip ship in ships)
                {
                    ship.Delete();
                }
                ships.clear();
                stored_formations.push_back(wing);
            }
            else if (ini.is_header("MsnSolarSave"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("solar_name"))
                    {
                        stored_solars.push_back(Text.Fit(ini.get_value_string(0), 47));
                    }
                }
            }
            else if (ini.is_header("MarkObj"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("name"))
                    {
                        marked_objects.push_back(Text.Fit(ini.get_value_string(0), 47));
                    }
                }
            }
            else if (ini.is_header("Invulnerables"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("invulnerable"))
                    {
                        bool flag = ini.get_value_bool(2);
                        float value = (float)ini.value_num(1);
                        invulnerables.push_back(new MissionInvulnerable(Text.Fit(ini.get_indexed_value(0), 47), value, flag));
                    }
                }
            }
            else if (ini.is_header("Decloaked"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("decloaked"))
                    {
                        decloaked_objects.push_back(Text.Fit(ini.get_value_string(0), 47));
                    }
                }
            }
            else if (ini.is_header("MsnVibeInfo"))
            {
                read_vibe_info(ini);
            }
        }

        behaviors.Delete();
        objectives.Delete();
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
                nickname = Text.Fit(ini.get_value_string(0), 32 - 1);
            }
            else if (ini.is_value("enabled"))
            {
                if (CRuntime.StrICmp(nickname, "RandomMission") == 0)
                {
                    continue;
                }

                foreach (MissionRandomEncounter encounter in random_encounters)
                {
                    if (CRuntime.StrICmp(encounter.name, nickname) == 0)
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
            else if (ini.is_value("encounter_type") && CRuntime.StrICmp(nickname, "RandomMission") == 0)
            {
                string? type = ini.get_value_string(0);
                MissionRandomEncounter encounter = new();
                encounter.name = nickname;
                encounter.enabled = false;

                if (string.CompareOrdinal(type, "TL_Attack") == 0)
                {
                    CreateEncounterParams("TLParams", ref encounter.@params.Out());
                    CreateEncounterPzr("TLPzr", ref encounter.pzr.Out());
                    encounter.pzr.ptr!.read(encounter.@params.ptr, ini);
                }
                else if (string.CompareOrdinal(type, "SP_Attack") == 0)
                {
                    CreateEncounterParams("SPParams", ref encounter.@params.Out());
                    CreateEncounterPzr("SPPzr", ref encounter.pzr.Out());
                    encounter.pzr.ptr!.read(encounter.@params.ptr, ini);
                }

                if (encounter.@params.ptr != null)
                {
                    encounter.@params.ptr.client = id;
                    encounter.@params.ptr.player = owner_player;
                    random_encounters.push_back(encounter);
                }
                else
                {
                    encounter.Delete();
                }
            }
        }
    }

    public void save_random_encounters(CFile? file)
    {
        foreach (MissionRandomEncounter encounter in random_encounters)
        {
            CFile.fprintf(file!, "[RandomEncounter]\n");
            CFile.fprintf(file!, "nickname = %s\n", encounter.name);
            CFile.fprintf(file!, "enabled = %d, %d\n", encounter.enabled ? 1 : 0, encounter.ships_joined);
            encounter.@params.ptr!.dump(file);
            CFile.fprintf(file!, "\n");
        }
    }

    public void store_objects()
    {
        foreach (MissionFormation stored in stored_formations)
        {
            stored.Delete();
        }
        stored_formations.clear();
        foreach (MissionStoredEncounter stored in stored_encounters)
        {
            stored.Delete();
        }
        stored_encounters.clear();
        stored_solars.clear();

        StdMultiMap<int, NpcShip?> followers = new();
        StdList<int> leaders = new();

        SystemInfo? system = null;
        if (FindPlayer(owner_client) != null)
        {
            system = owner_player!.get_system();
        }

        for (StdMap<uint, NpcShip?>.Iterator it = npc_ships.begin(); it != npc_ships.end(); ++it)
        {
            NpcShip npc = it.Value.second!;

            if (npc.has_label(ID_MISSION_RANDOM_ENCOUNTER))
            {
                foreach (MissionRandomEncounter wing in random_encounters)
                {
                    if (!npc.has_label(wing.id.id))
                    {
                        continue;
                    }

                    StdList<MissionStoredEncounter>.Iterator record = stored_encounters.begin();
                    bool found = false;
                    for (; record != stored_encounters.end(); ++record)
                    {
                        if (record.Value.leader == npc.get_leader_id())
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        stored_encounters.push_back(new MissionStoredEncounter());
                        record = Std.prev(stored_encounters.end());
                        record.Value.owner = wing.id;
                        record.Value.leader = npc.get_leader_id();
                        record.Value.ol_priority = (int)npc.get_priority();
                        record.Value.num_ships = 1;
                    }
                    else
                    {
                        record.Value.num_ships++;
                    }

                    VectorSet<uint> classes = new();
                    classes.assign(npc.members.data());
                    record.Value.ship_types.push_back(new StdPair<VectorSet<uint>, float>(classes, 1.0f));
                    record.Value.names.push_back(Text.Fit(npc.nickname, 47));

                    if (npc.formation_position == 0 || npc.leader == -1)
                    {
                        record.Value.transform.Translation = npc.get_position();
                        record.Value.transform.Orientation = npc.get_orientation();
                        if (found)
                        {
                            record.Value.ol_priority = (int)npc.get_priority();
                        }
                        record.Value.hit_pts = GetHitPoints(npc);

                        if (npc.behavior.ptr != null)
                        {
                            record.Value.behavior = npc.behavior.ptr;
                            record.Value.behavior.set_owner(null);
                        }
                        else
                        {
                            DirectiveList directives = npc.get_directives();
                            AssignDirectives(record.Value.objectives, directives);
                            directives.Delete();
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
                    followers.insert(new StdPair<int, NpcShip?>(leader, npc));
                    if (Std.find(leaders.begin(), leaders.end(), leader) == leaders.end())
                    {
                        leaders.push_back(leader);
                    }
                    continue;
                }

                MissionFormation? source = find_formation(npc.nickname);
                if (source == null)
                {
                    continue;
                }

                stored_formations.push_back(source.Clone());
                MissionFormation formation = stored_formations.back();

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
                formation.ships.clear();
                record.hit_points = GetHitPoints(npc);
                formation.ships.push_back(record.Clone());
                StoreShip(formation.ships.front(), npc);
            }
        }

        foreach (int leader in leaders)
        {
            stored_formations.push_back(new MissionFormation());
            MissionFormation formation = stored_formations.back();

            MissionFormation? source = null;
            StdVector<MissionShip> ships = new(() => new MissionShip());

            StdMultiMap<int, NpcShip?>.Iterator last = followers.upper_bound(leader);
            for (StdMultiMap<int, NpcShip?>.Iterator follower = followers.lower_bound(leader); follower != last;
                ++follower)
            {
                NpcShip npc = follower.Value.second!;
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
                    ships.push_back(record.Clone());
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

                ships.insert(ships.begin(), record.Clone());
                StoreShip(ships.front(), npc);
            }

            if (source != null)
            {
                foreach (MissionShip replaced in formation.ships)
                {
                    replaced.Delete();
                }
                formation.ships.CopyFromDeep(ships);
            }

            Std.sort(formation.ships.begin(), formation.ships.end(), new FormationPositionLess { mission = this }.Invoke);

            foreach (MissionShip ship in ships)
            {
                ship.Delete();
            }
        }

        foreach (MissionSolar solar in solars)
        {
            if (system != null && system.get_id() == solar.system && solar.state == 1)
            {
                stored_solars.push_back(solar.name);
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
                    DirectiveList directives = ToDirectiveList(encounter.objectives);
                    wing.@params.ptr!.create_ships(encounter.transform, encounter.num_ships,
                        directives, encounter.ship_types, encounter.names,
                        (Pub.AI.DirectivePriority)encounter.ol_priority, 0);
                    directives.Delete();
                    break;
                }
            }
        }

        foreach (MissionFormation wing in stored_formations)
        {
            if (wing.ships.empty())
            {
                continue;
            }

            MissionShip leader = wing.ships.front();
            NpcShip? ship = find_ship(leader.nickname);
            if (ship == null)
            {
                continue;
            }

            if (leader.behavior.@object != null)
            {
                ship.set_behavior((MetaBehavior?)leader.behavior.@object, true, true);
            }
            else
            {
                DirectiveList directives = ToDirectiveList(leader.objectives);
                ship.set_directives(directives, ship.get_priority());
                directives.Delete();
            }
        }

        foreach (MissionFormation stored in stored_formations)
        {
            stored.Delete();
        }
        stored_formations.clear();
        foreach (MissionStoredEncounter stored in stored_encounters)
        {
            stored.Delete();
        }
        stored_encounters.clear();
    }
}

internal static partial class MissionSave_cpp
{
    internal static void WriteOrientation(CFile? file, in Transform transform)
    {
        Matrix3 orientation = transform.Orientation;
        CFile.fprintf(file!, "orientation = %f,%f,%f, %f,%f,%f, %f,%f,%f\n",
            orientation.M00, orientation.M01, orientation.M02,
            orientation.M10, orientation.M11, orientation.M12,
            orientation.M20, orientation.M21, orientation.M22);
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

    internal static void WriteDirectives(CFile? file, RefCounted? behavior, RefList objectives)
    {
        if (behavior != null)
        {
            CFile.fprintf(file!, "\n[MetaBehavior]\n");
            CFile.fputs(((GuideBehavior)behavior).line, file!);
        }
        else if (!objectives.items.empty())
        {
            CFile.fprintf(file!, "\n[MObjective]\n");
            foreach (RefCounted? directive in objectives.items)
            {
                ((NpcDirective)directive!).dump(file);
            }
        }
    }

    internal static void StoreShip(MissionShip record, NpcShip? npc)
    {
        if (npc!.behavior.ptr != null)
        {
            record.behavior.CopyFrom(npc.behavior.ptr);
            npc.behavior.ptr.set_owner(null);
        }
        else
        {
            record.init_objectives.id = ID_LOCAL_OBJECTIVE;
            DirectiveList directives = npc.get_directives();
            AssignDirectives(record.objectives, directives);
            directives.Delete();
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
