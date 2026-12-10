
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionIni_cpp;

public partial class Mission
{
    public virtual void read_ini(INI_Reader ini)
    {
        ini.reset();
        mission_title.clear();
        mission_offer.clear();

        while (ini.read_header())
        {
            if (ini.is_header("MsnLoot"))
            {
                loots.push_back(new MissionLoot());
                MissionLoot loot = loots.back();

                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        loot.name = ini.get_value_string(0);
                        loot.labels.push_back(CreateID(loot.name));
                    }
                    else if (ini.is_value("archetype"))
                    {
                        string archetype = Text.Fit(ini.get_value_string(0), 63);
                        Pub.GetEquipmentID(ref loot.loot.archID, archetype);
                    }
                    else if (ini.is_value("string_id"))
                    {
                        loot.loot.infocard = (uint)ini.get_value_int(0);
                    }
                    else if (ini.is_value("position"))
                    {
                        loot.loot.position = ReadVector(ini);
                    }
                    else if (ini.is_value("rel_pos_obj"))
                    {
                        loot.rel_object = ini.get_value_string(0);
                        loot.rel_pos = true;
                    }
                    else if (ini.is_value("rel_pos_offset"))
                    {
                        float z = (float)ini.value_num(2);
                        float y = (float)ini.value_num(1);
                        float x = (float)ini.value_num(0);
                        loot.rel_offset = new Vector(x, y, z);
                    }
                    else if (ini.is_value("orientation"))
                    {
                        loot.loot.orientation = new Matrix3(ReadQuaternion(ini));
                    }
                    else if (ini.is_value("velocity"))
                    {
                        loot.loot.velocity = ReadVector(ini);
                    }
                    else if (ini.is_value("angular_velocity"))
                    {
                        loot.loot.angularVelocity = ReadVector(ini);
                    }
                    else if (ini.is_value("equip_amount"))
                    {
                        loot.loot.count = (uint)ini.get_value_int(0);
                    }
                    else if (ini.is_value("health"))
                    {
                        loot.loot.hitPtsPercentage = ini.get_value_float(0);
                    }
                    else if (ini.is_value("label"))
                    {
                        loot.labels.push_back(CreateID(ini.get_value_string(0)));
                    }
                    else if (ini.is_value("can_jettison"))
                    {
                        loot.mission_loot = !ini.get_value_bool(0);
                    }
                }
            }
            else if (ini.is_header("MsnSolar"))
            {
                solars.push_back(new MissionSolar());
                MissionSolar solar = solars.back();

                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        solar.name = ini.get_value_string();
                        solar.labels.push_back(CreateID(solar.name));
                    }
                    else if (ini.is_value("position"))
                    {
                        float z = (float)ini.value_num(2);
                        float y = (float)ini.value_num(1);
                        float x = (float)ini.value_num(0);
                        solar.transform.Translation = new Vector(x, y, z);
                    }
                    else if (ini.is_value("orientation"))
                    {
                        solar.transform.Orientation = new Matrix3(ReadQuaternion(ini));
                    }
                    else if (ini.is_value("faction"))
                    {
                        Pub.Reputation.GetReputationGroup(ref solar.faction, ini.get_value_string());
                    }
                    else if (ini.is_value("string_id"))
                    {
                        solar.text.begin_mad_lib((uint)ini.get_value_int(0));
                        solar.text.end_mad_lib();
                    }
                    else if (ini.is_value("pilot"))
                    {
                        if (LoadPilotPersonality(CreateID(ini.get_value_string(0)), solar.personality))
                        {
                            solar.has_pilot = true;
                        }
                    }
                    else if (ini.is_value("archetype"))
                    {
                        solar.archetype = Pub.GetNicknameId(ini.get_value_string());
                    }
                    else if (ini.is_value("loadout"))
                    {
                        Pub.GetLoadoutID(ref solar.loadout, ini.get_value_string());
                    }
                    else if (ini.is_value("system"))
                    {
                        Pub.GetSystemID(ref solar.system, ini.get_value_string(0));
                    }
                    else if (ini.is_value("base"))
                    {
                        Pub.GetBaseID(ref solar.@base, ini.get_value_string());
                    }
                    else if (ini.is_value("voice"))
                    {
                        Pub.GetVoiceID(ref solar.voice, ini.get_value_string(0));
                    }
                    else if (ini.is_value("radius"))
                    {
                        solar.radius = (float)ini.value_num(0);
                    }
                    else if (ini.is_value("label"))
                    {
                        solar.labels.push_back(CreateID(ini.get_value_string()));
                    }
                    else if (ini.is_value("costume"))
                    {
                        ReadSpaceCostume(ref solar.costume, ini);
                    }
                    else if (ini.is_value("visit"))
                    {
                        if (CRuntime.StrICmp(ini.get_value_string(0), "unknowable") == 0)
                        {
                            solar.visit = 0x80;
                        }
                    }
                }
            }
            else if (ini.is_header("MsnShip") || ini.is_header("MsnFormation"))
            {
                formations.push_back(new MissionFormation());
                read_ship(ini, formations.back(), formations);
            }
            else if (ini.is_header("MsnRandEnc"))
            {
                MissionRandomEncounter encounter = new();
                encounter.enabled = false;

                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        encounter.name = ini.get_value_string(0);
                        encounter.id = ini.get_value_string(0);
                    }
                    else if (ini.is_value("encounter_type"))
                    {
                        CreateRandomEncounter(encounter, ini.get_value_string(0), ini);
                        if (encounter.@params.ptr != null)
                        {
                            encounter.@params.ptr.ids.push_back(encounter.id.id);
                            encounter.@params.ptr.ids.push_back(ID_MISSION_RANDOM_ENCOUNTER);
                            encounter.@params.ptr.client = id;
                            encounter.@params.ptr.player = owner_player;
                        }
                    }
                }

                if (encounter.@params.ptr != null)
                {
                    random_encounters.push_back(encounter);
                }
                else
                {
                    encounter.Delete();
                }
            }
            else if (ini.is_header("ObjList"))
            {
                RefList objects = new();
                ID_String nickname = new();
                ReadObjList(ini, objects, ref nickname);
                if (!obj_lists.insert(new StdPair<uint, RefList>(nickname.get_id(), objects)).second)
                {
                    objects.Delete();
                }
            }
            else if (ini.is_header("MetaBehavior"))
            {
                RefList behaviors = new();
                ID_String nickname = new();
                ReadMetaBehaviorDefs(ini, behaviors, ref nickname);
                if (!meta_behaviors.insert(new StdPair<uint, RefList>(nickname.get_id(), behaviors)).second)
                {
                    behaviors.Delete();
                }
            }
            else if (ini.is_header("Dialog"))
            {
                ini.read_value();
                if (ini.is_value("nickname"))
                {
                    uint nickname = CreateID(ini.get_value_string(0));
                    Dialog dialog = new(id);
                    dialog.read(ini);
                    g_dialogs.insert(new StdPair<uint, Dialog>(nickname, dialog));
                }
            }
            else if (ini.is_header("Mission"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("mission_title"))
                    {
                        mission_title.begin_mad_lib((uint)ini.get_value_int(0));
                        mission_title.end_mad_lib();
                    }
                    else if (ini.is_value("mission_offer"))
                    {
                        mission_offer.begin_mad_lib((uint)ini.get_value_int(0));
                        mission_offer.end_mad_lib();
                    }
                    else if (ini.is_value("reward"))
                    {
                        reward = ini.get_value_int(0);
                    }
                    else if (ini.is_value("npc_ship_file"))
                    {
                        using INI_Reader npc_ini = new();
                        OpenDataIni(ini.get_value_string(0), npc_ini);
                        LoadNpcShipArchs(npc_ini, npc_ship_archs);
                        npc_ini.close();
                    }
                }
            }
            else if (ini.is_header("NNObjective"))
            {
                ReadObjective(ini, this, first_player()!.objectives);
            }
        }
    }

    public void read_ship(INI_Reader ini, MissionFormation ship, StdList<MissionFormation> ships)
    {
        ship.ships.push_back(new MissionShip());
        MissionShip member = ship.ships.back();
        MissionShip dropped = new();

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                ship.nickname = ini.get_value_string();
                member.nickname = ship.nickname;
                member.labels.push_back(CreateID(ini.get_value_string()));
            }
            else if (ini.is_value("npc"))
            {
                member.npc_nickname = ini.get_value_string();
            }
            else if (ini.is_value("random_name"))
            {
                member.random_name = ini.get_bool(0);
            }
            else if (ini.is_value("label"))
            {
                member.labels.push_back(CreateID(ini.get_value_string()));
            }
            else if (ini.is_value("init_objectives"))
            {
                if (member.init_metabehavior.IsEmpty())
                {
                    member.init_objectives = ini.get_value_string(0);
                }
            }
            else if (ini.is_value("init_metabehavior"))
            {
                if (member.init_objectives.IsEmpty())
                {
                    member.init_metabehavior = ini.get_value_string(0);
                }
            }
            else if (ini.is_value("jumper"))
            {
                bool jumper = ini.get_bool(0);
                member.jumper = jumper;
                member.original_jump_flag = jumper;
            }
            else if (ini.is_value("cargo"))
            {
                uint good = 0;
                if (Pub.GetGoodID(ref good, ini.get_value_string(0)) == 0)
                {
                    member.cargo.push_back(new StdPair<uint, uint>(good, (uint)DoubleToInt(ini.value_num(1))));
                }
            }
            else if (ini.is_value("hit_points"))
            {
                int hit_points = ini.get_value_int(0);
                member.hit_points = hit_points;
                member.initial_hit_points = hit_points;
            }
            else if (ini.is_value("radius"))
            {
                member.radius = (float)ini.value_num(0);
            }
            else if (ini.is_value("system"))
            {
                uint system = 0;
                if (Pub.GetSystemID(ref system, ini.get_value_string(0)) == 0)
                {
                    SystemInfo? info = GetSystemInfo(system);
                    if (info != null)
                    {
                        ship.system = info;
                    }
                }
            }
            else if (ini.is_value("position"))
            {
                float z = (float)ini.value_num(2);
                float y = (float)ini.value_num(1);
                float x = (float)ini.value_num(0);
                ship.transform.Translation = new Vector(x, y, z);
            }
            else if (ini.is_value("rel_pos"))
            {
                ship.rel_pos = true;
                ship.rel_angle = (float)ini.value_num(0) * MathConstants.DegreesToRadians;
                ship.rel_object = ini.get_value_string(1);
                if (!ini.is_value_empty(2))
                {
                    ship.rel_distance = (float)ini.value_num(2);
                }
            }
            else if (ini.is_value("orientation"))
            {
                ship.has_orientation = true;
                ship.transform.Orientation = new Matrix3(ReadQuaternion(ini));
            }
            else if (ini.is_value("arrival_obj"))
            {
                foreach (MissionShip arriving in ship.ships)
                {
                    arriving.radius = 0.0f;
                }
                ship.arrival_object = ini.get_value_string(0);
                if (!ini.is_value_empty(1))
                {
                    ship.arrival_index = ini.get_value_int(1);
                }
            }
            else if (ini.is_value("formation"))
            {
                if (member != dropped)
                {
                    ship.ships.back().Delete();
                    ship.ships.pop_back();
                    member = dropped;
                }
                ship.formation = ini.get_value_string(0);
            }
            else if (ini.is_value("ship"))
            {
                if (member != dropped)
                {
                    ship.ships.back().Delete();
                    ship.ships.pop_back();
                    member = dropped;
                }

                string name = Text.Fit(ini.get_value_string(0), 47);
                for (StdList<MissionFormation>.Iterator it = ships.begin(); it != ships.end(); ++it)
                {
                    if (name == it.Value.nickname && !it.Value.ships.empty())
                    {
                        ship.ships.push_back(it.Value.ships.front().Clone());
                        it.Value.Delete();
                        ships.erase(it);
                        break;
                    }
                }
            }
        }

        dropped.Delete();
    }
}

internal static partial class MissionIni_cpp
{
    internal static Quaternion ReadQuaternion(INI_Reader ini)
    {
        float z = (float)ini.value_num(3);
        float y = (float)ini.value_num(2);
        float x = (float)ini.value_num(1);
        float w = (float)ini.value_num(0);
        Quaternion q = new(w, x, y, z);
        q.Normalize();
        return q;
    }

    internal static Vector ReadVector(INI_Reader ini)
    {
        float z = ini.get_value_float(2);
        float y = ini.get_value_float(1);
        float x = ini.get_value_float(0);
        return new Vector(x, y, z);
    }

    internal static void CreateRandomEncounter(MissionRandomEncounter encounter, string? type, INI_Reader ini)
    {
        if (CRuntime.StrICmp(type, "TL_Attack") == 0)
        {
            CreateEncounterParams("TLParams", ref encounter.@params.Out());
            CreateEncounterPzr("TLPzr", ref encounter.pzr.Out());
            encounter.pzr.ptr!.read(encounter.@params.ptr, ini);
        }
        else if (CRuntime.StrICmp(type, "SP_Attack") == 0)
        {
            CreateEncounterParams("SPParams", ref encounter.@params.Out());
            CreateEncounterPzr("SPPzr", ref encounter.pzr.Out());
            encounter.pzr.ptr!.read(encounter.@params.ptr, ini);
        }
    }
}
