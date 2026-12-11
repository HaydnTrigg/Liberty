
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.IO;
using static System.FormattableString;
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
                        if (!triggers.ContainsKey(nickname.id))
                        {
                            MissionTrigger trigger = new(this, nickname);

                            trigger.read(ini);
                            triggers.Add(nickname.id, trigger);
                            if (trigger.state == MissionTrigger.ACTIVE)
                            {
                                start_triggers.TryAdd(nickname.id, nickname.id);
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
                npcs.TryAdd(nickname.id, npc);
            }
            else if (ini.is_header("Dialog") && ini.read_value())
            {
                do
                {
                    if (ini.is_value("line") && string.Equals(ini.get_value_string(1), PLAYER_NICKNAME, StringComparison.OrdinalIgnoreCase))
                    {
                        string speaker = CutText(ini.get_value_string(0), MaxNicknameLength);
                        if (find_costume(speaker) is Costume costume)
                        {
                            player_costumes.AddUnique(costume);
                        }
                    }
                }
                while (ini.read_value());
            }
        }
    }

    public new void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"mission_accepted = {(owner_player!.get_mission() == id ? 1 : 0)}"));
        file!.WriteLine(ContentModule.Current.g_att_clamp ? "att_clamp = true" : "att_clamp = false");
        file!.WriteLine(GetTradelaneAttacks() ? "tradelane_attacks = true" : "tradelane_attacks = false");
        file!.WriteLine(ContentModule.Current.g_scan_clamp ? "scan_clamp = true" : "scan_clamp = false");
        file!.WriteLine(IsGcsDisabled() ? "gcs_clamp = true" : "gcs_clamp = false");
        file!.WriteLine(GetHostileClamp() ? "hostile_clamp = true" : "hostile_clamp = false ");
        file!.WriteLine(GetRandomPop() ? "random_pop = true" : "random_pop = false");
        file!.WriteLine(Invariant($"msn_offer = {(int)mission_offer.strid}"));
        file!.WriteLine(Invariant($"msn_title = {(int)mission_title.strid}"));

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
                    file!.WriteLine(Invariant($"rtc = {rtc.file}, {(rtc.repeatable ? "true" : "false")}"));
                }
            }

            foreach (MissionAmbiScene script in ambi_scenes)
            {
                file!.WriteLine(Invariant($"ambi_scene = {script.script}, {script.room}, {script.@base}"));
            }

            foreach (string name in friendly_fire_excused)
            {
                file!.WriteLine(Invariant($"friendly_fire_excused = {name}"));
            }

            foreach (KeyValuePair<uint, MissionTrigger> trigger in active_triggers)
            {
                file!.WriteLine();
                file!.WriteLine("[TriggerSave]");
                file!.WriteLine(Invariant($"trigger = {trigger.Key}"));
                trigger.Value.save(file);
            }
        }
        else
        {
            file!.WriteLine();
            file!.WriteLine("[TriggerSave]");
            file!.WriteLine(Invariant($"trigger = {save_trigger.id}"));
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

                        rtc.file = CutText(ini.get_value_string(0), MaxFileNameLength);
                        rtc.repeatable = ini.get_value_bool(1);
                        rtcs.Add(rtc);
                        rtcs_read = true;
                    }
                    else if (ini.is_value("ambi_scene"))
                    {
                        MissionAmbiScene script = new();

                        script.script = CutText(ini.get_value_string(0), MaxFileNameLength);
                        script.room = (uint)ini.get_value_int(1);
                        script.@base = (uint)ini.get_value_int(2);
                        ambi_scenes.Add(script);
                    }
                    else if (ini.is_value("friendly_fire_excused"))
                    {
                        friendly_fire_excused.Add(CutText(ini.get_value_string(0), MaxNicknameLength));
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
                        ContentModule.Current.g_att_clamp = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("tradelane_attacks"))
                    {
                        SetTradelaneAttacks(ini.get_value_bool(0));
                    }
                    else if (ini.is_value("scan_clamp"))
                    {
                        ContentModule.Current.g_scan_clamp = ini.get_value_bool(0);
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
                        active_triggers.Clear();
                        start_triggers.Clear();
                        pending_triggers.Clear();
                    }

                    uint trigger_id = (uint)ini.get_value_int(0);

                    start_triggers.TryAdd(trigger_id, trigger_id);

                    if (triggers.TryGetValue(trigger_id, out MissionTrigger? trigger))
                    {
                        trigger.condition!.load(ini);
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
    }
}
