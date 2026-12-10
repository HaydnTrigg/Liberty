
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionState_cpp;

public partial class MissionBase
{
    public override void read_ini(INI_Reader ini)
    {
        base.read_ini(ini);
        ini.reset();

        while (ini.read_header())
        {
            if (ini.is_header("Trigger"))
            {
                ID_String nickname = new();

                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        nickname.id = CreateID(ini.get_value_string());
                        if (triggers.find(nickname.id) == triggers.end())
                        {
                            MissionTrigger trigger = new(this, nickname);

                            trigger.read(ini);
                            triggers.insert(new StdPair<uint, MissionTrigger>(nickname.id, trigger));
                            if (trigger.state == MissionTrigger.ACTIVE)
                            {
                                start_triggers.insert(new StdPair<uint, uint>(nickname.id, nickname.id));
                            }
                        }
                    }
                    else if (ini.is_value("State"))
                    {
                        parse_state(ini.get_value_string(0));
                    }
                }
            }
            else if (ini.is_header("NPC"))
            {
                SpaceNpc npc = new();
                ID_String nickname = new();

                ReadSpaceNpc(ref nickname, npc, ini);
                npcs.insert(new StdPair<uint, SpaceNpc>(nickname.id, npc));
            }
            else if (ini.is_header("Dialog") && ini.read_value())
            {
                do
                {
                    if (ini.is_value("line") && CRuntime.StrICmp(ini.get_value_string(1), PLAYER_NICKNAME) == 0)
                    {
                        string speaker = Text.Fit(ini.get_value_string(0), 47);
                        ref Costume costume = ref find_costume(speaker);

                        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref costume))
                        {
                            player_costumes.insert(costume);
                        }
                    }
                }
                while (ini.read_value());
            }
        }
    }

    public new void save(CFile? file)
    {
        CFile.fprintf(file!, "mission_accepted = %d\n", owner_player!.get_mission() == id ? 1 : 0);
        CFile.fprintf(file!, g_att_clamp ? "att_clamp = true\n" : "att_clamp = false\n");
        CFile.fprintf(file!, GetTradelaneAttacks() ? "tradelane_attacks = true\n" : "tradelane_attacks = false\n");
        CFile.fprintf(file!, g_scan_clamp ? "scan_clamp = true\n" : "scan_clamp = false\n");
        CFile.fprintf(file!, IsGcsDisabled() ? "gcs_clamp = true\n" : "gcs_clamp = false\n");
        CFile.fprintf(file!, GetHostileClamp() ? "hostile_clamp = true\n" : "hostile_clamp = false \n");
        CFile.fprintf(file!, GetRandomPop() ? "random_pop = true\n" : "random_pop = false\n");
        CFile.fprintf(file!, "msn_offer = %d\n", mission_offer.strid);
        CFile.fprintf(file!, "msn_title = %d\n", mission_title.strid);

        if (nav_path.active)
        {
            nav_path.save(file);
        }

        if (!at_save_point)
        {
            foreach (MissionRtc rtc in rtcs)
            {
                if (!rtc.played)
                {
                    CFile.fprintf(file!, "rtc = %s, %s\n", rtc.file, rtc.repeatable ? "true" : "false");
                }
            }

            foreach (MissionAmbiScene script in ambi_scenes)
            {
                CFile.fprintf(file!, "ambi_scene = %s, %u, %u\n", script.script, script.room,
                    script.@base);
            }

            foreach (string name in friendly_fire_excused)
            {
                CFile.fprintf(file!, "friendly_fire_excused = %s\n", name);
            }

            CFile.fprintf(file!, "story_cue = %d\n", story_cue);

            foreach (StdMap<uint, MissionTrigger>.Iterator trigger in active_triggers)
            {
                CFile.fprintf(file!, "\n[TriggerSave]\n");
                CFile.fprintf(file!, "trigger = %u\n", trigger.Value.first);
                trigger.Value.second.save(file);
            }
        }
        else
        {
            CFile.fprintf(file!, "\n[TriggerSave]\n");
            CFile.fprintf(file!, "trigger = %u\n", save_trigger.id);
        }
    }

    public new void load(INI_Reader ini)
    {
        bool triggers_read = false;
        bool rtcs_read = false;
        bool objectives_read = false;
        bool state_read = false;

        while (ini.read_header())
        {
            if (ini.is_header("MissionState"))
            {
                state_loaded = true;
                state_read = true;
                while (ini.read_value())
                {
                    if (ini.is_value("rtc"))
                    {
                        if (!rtcs_read)
                        {
                            end_rtcs();
                        }

                        MissionRtc rtc = new();

                        rtc.file = Text.Fit(ini.get_value_string(0), 127);
                        rtc.repeatable = ini.get_value_bool(1);
                        rtcs.push_back(rtc);
                        rtcs_read = true;
                    }
                    else if (ini.is_value("ambi_scene"))
                    {
                        MissionAmbiScene script = new();

                        script.script = Text.Fit(ini.get_value_string(0), 127);
                        script.room = (uint)ini.get_value_int(1);
                        script.@base = (uint)ini.get_value_int(2);
                        ambi_scenes.push_back(script);
                    }
                    else if (ini.is_value("friendly_fire_excused"))
                    {
                        friendly_fire_excused.push_back(Text.Fit(ini.get_value_string(0), 47));
                    }
                    else if (ini.is_value("mission_accepted"))
                    {
                        if (ini.get_value_bool(0) == true && FindPlayer(owner_client) != null)
                        {
                            ID_String npc = new();

                            owner_player!.start_mission(id, 0, in npc, false, 0);
                            if (story != null)
                            {
                                story.mission_event(MISSION_EVENT_STATE, story_state, id);
                            }
                        }
                    }
                    else if (ini.is_value("att_clamp"))
                    {
                        g_att_clamp = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("tradelane_attacks"))
                    {
                        SetTradelaneAttacks(ini.get_value_bool(0));
                    }
                    else if (ini.is_value("scan_clamp"))
                    {
                        g_scan_clamp = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("gcs_clamp"))
                    {
                        SetGcsDisabled(ini.get_value_bool(0));
                    }
                    else if (ini.is_value("random_pop"))
                    {
                        SetRandomPop(ini.get_value_bool(0));
                    }
                    else if (ini.is_value("hostile_clamp"))
                    {
                        SetHostileClamp(ini.get_value_bool(0));
                    }
                    else if (ini.is_value("msn_offer"))
                    {
                        if (ini.get_value_int(0) != 0)
                        {
                            SetMadLib(mission_offer, ini);
                        }
                    }
                    else if (ini.is_value("msn_title"))
                    {
                        if (ini.get_value_int(0) != 0)
                        {
                            SetMadLib(mission_title, ini);
                        }
                    }
                    else if (ini.is_value("nnpath"))
                    {
                        hide_objectives();
                        nav_path.load_path(ini, this);
                    }
                }
            }
            else if (ini.is_header("TriggerSave"))
            {
                while (ini.read_value())
                {
                    if (!ini.is_value("trigger"))
                    {
                        continue;
                    }

                    if (!triggers_read)
                    {
                        active_triggers.clear();
                        start_triggers.clear();
                        pending_triggers.clear();
                    }

                    uint trigger_id = (uint)ini.get_value_int(0);

                    start_triggers.insert(new StdPair<uint, uint>(trigger_id, trigger_id));

                    StdMap<uint, MissionTrigger>.Iterator trigger = triggers.find(trigger_id);
                    if (trigger != triggers.end())
                    {
                        trigger.Value.second.condition!.load(ini);
                    }
                    triggers_read = true;
                }
            }
            else if (ini.is_header("NNObjective") && state_read)
            {
                if (!objectives_read)
                {
                    clear_objectives();
                    objectives_read = true;
                }
                ReadObjective(ini, this, first_player()!.objectives);
            }
            else if (ini.is_header("BStoryMissionDone"))
            {
                return;
            }
        }
    }
}

internal static partial class MissionState_cpp
{
    internal static void SetMadLib(FmtStr text, INI_Reader ini)
    {
        text.destroy();
        text.Zero();
        text.begin_mad_lib((uint)ini.get_value_int(0));
        text.end_mad_lib();
    }
}
