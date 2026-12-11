
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Collections.Immutable;
using static System.FormattableString;
using static Liberty.Game.Content.Census_cpp;

public static partial class Globals
{
    public static void CensusFmtStr(CensusWriter census, string? key, FmtStr text)
    {
        using CensusScope scope = new(census, key);
        census.integer("strid", text.strid);

        byte[] buffer = new byte[(int)(text.get_flattened_size() + 16)];
        int size = text.flatten(buffer, (uint)buffer.Length);
        string hex = "";
        for (int i = 0; i < size; i++)
        {
            string digits = $"{buffer[i]:x2}";
            hex += digits;
        }
        census.text("flattened", hex);
    }

    public static void CensusVignetteTree(CensusWriter census)
    {
        VignetteDecisionTree? tree = ContentModule.Current.g_vignette_generator as VignetteDecisionTree;
        using CensusScope scope = new(census, "vignette_tree");
        census.flag("present", tree != null);
        if (tree == null)
        {
            return;
        }

        census.flag("built", tree.built);
        census.hex("root", tree.root);
        {
            using CensusScope leaves = new(census, "leaf");
            census.integer("count", tree.leaves.Count);
            for (int i = 0; i < tree.leaves.Count; i++)
            {
                string key = $"[{i}]";
                census.hex(key, tree.leaves[i]);
            }
        }

        void writeText(string? key, EncounterText text)
        {
            using CensusScope element = new(census, key);
            census.integer("strid", text.strid);
            CensusFmtStr(census, "text", text.text);
            census.integer("params", text.@params.Count);
            for (int p = 0; p < text.@params.Count; p++)
            {
                string name = $"param[{p}]";
                census.integer(name, text.@params[p]);
            }
        }

        census.integer("node_count", tree.nodes.Count);
        foreach (KeyValuePair<uint, VignetteNode> entry in tree.nodes)
        {
            VignetteNode node = entry.Value;
            using CensusScope element = new(census, $"node 0x{entry.Key:x8}");
            census.hex("nickname", node.nickname.id);
            census.hex("id", node.id);
            {
                List<uint> ids = node.parents;
                using CensusScope list = new(census, "parent");
                census.integer("count", ids.Count);
                for (int i = 0; i < ids.Count; i++)
                {
                    string key = $"[{i}]";
                    census.hex(key, ids[i]);
                }
            }
            {
                using CensusScope list = new(census, "child");
                census.integer("count", node.children.Count);
                for (int i = 0; i < node.children.Count; i++)
                {
                    string key = $"[{i}]";
                    census.hex(key, node.children[i]);
                }
            }
            census.flag("implemented", node.implemented);
            {
                using CensusScope list = new(census, "range");
                census.integer("count", node.ranges.ranges.Count);
                int index = 0;
                foreach (VignetteRange range in node.ranges.ranges)
                {
                    using CensusScope item = new(census, $"[{index++}]");
                    census.real("low", range.low);
                    census.real("high", range.high);
                }
            }

            VignetteNodeData data = node.data;
            using CensusScope dataScope = new(census, "data");
            census.real("weight", data.weight);
            {
                using CensusScope list = new(census, "offer_text");
                census.integer("count", data.offer_texts.Count);
                for (int i = 0; i < data.offer_texts.Count; i++)
                {
                    VignetteOfferText offer = data.offer_texts[i];
                    using CensusScope item = new(census, $"[{i}]");
                    census.flag("append", offer.append_mode);
                    census.integer("lines", offer.lines.Count);
                    for (int l = 0; l < offer.lines.Count; l++)
                    {
                        VignetteOfferLine line = offer.lines[l];
                        using CensusScope lineScope = new(census, $"line[{l}]");
                        census.integer("strid", line.strid);
                        census.integer("number", line.number);
                        census.integer("params", line.@params.Count);
                        for (int p = 0; p < line.@params.Count; p++)
                        {
                            string key = $"param[{p}]";
                            census.integer(key, line.@params[p]);
                        }
                    }
                }
            }
            {
                using CensusScope list = new(census, "objective_text");
                census.integer("count", data.objective_texts.Count);
                foreach (KeyValuePair<int, EncounterText> objective in data.objective_texts)
                {
                    string key = Invariant($"[{objective.Key}]");
                    writeText(key, objective.Value);
                }
            }
            writeText("failure_text", data.failure_text);
            writeText("reward_text", data.reward_text);
            census.real("difficulty.low", data.difficulty.low);
            census.real("difficulty.high", data.difficulty.high);
            {
                using CensusScope list = new(census, "offer_group");
                census.integer("count", data.offer_groups.Count);
                for (int i = 0; i < data.offer_groups.Count; i++)
                {
                    string key = $"[{i}]";
                    census.hex(key, data.offer_groups[i]);
                }
            }
            {
                using CensusScope list = new(census, "hostile_group");
                census.integer("count", data.hostile_groups.Count);
                for (int i = 0; i < data.hostile_groups.Count; i++)
                {
                    string key = $"[{i}]";
                    census.hex(key, data.hostile_groups[i]);
                }
            }
            {
                using CensusScope list = new(census, "comm_sequence");
                census.integer("count", data.comm_sequence.Count);
                for (int i = 0; i < data.comm_sequence.Count; i++)
                {
                    VignetteCommLine comm = data.comm_sequence[i];
                    using CensusScope item = new(census, $"[{i}]");
                    census.integer("event", comm.@event);
                    census.integer("receiver", comm.receiver);
                    census.real("min_delay", comm.min_delay);
                    census.real("max_delay", comm.max_delay);
                    census.integer("lines", comm.lines.Count);
                    for (int l = 0; l < comm.lines.Count; l++)
                    {
                        using CensusScope lineScope = new(census, $"line[{l}]");
                        census.integer("id", comm.lines[l].id);
                        census.text("text", comm.lines[l].text);
                    }
                }
            }
            census.hex("zone_types", data.zone_types);
        }
    }

    public static void ContentCensus(CensusWriter? census)
    {
        CensusVoicesSection(census);

        census.section("content.empathy");
        CensusEmpathy(census);

        CensusFormationSection(census);
        CensusPilotSection(census);
        CensusNpcSection(census);
        CensusFactionSection(census);
        CensusShipClassSection(census);
        CensusLootSection(census);
        CensusScriptSection(census);
        CensusRankSection(census);

        census.section("content.news");
        CensusNews(census);

        CensusMissionBaseSection(census);
        CensusSystemSection(census);
        CensusVignetteSection(census);
    }
}

internal static partial class Census_cpp
{
    internal static void WriteIdList(CensusWriter census, string? key, List<uint> ids)
    {
        using CensusScope scope = new(census, key);
        census.integer("count", ids.Count);
        int index = 0;
        foreach (uint id in ids)
        {
            string name = $"[{index++}]";
            census.hex(name, id);
        }
    }

    internal static void WriteReals(CensusWriter census, string? key, global::System.ReadOnlySpan<float> values, int count)
    {
        for (int i = 0; i < count; i++)
        {
            string name = $"{key}[{i}]";
            census.real(name, values[i]);
        }
    }

    internal static void WriteCostume(CensusWriter census, string? key, in Costume costume)
    {
        using CensusScope scope = new(census, key);
        census.hex("head", costume.head);
        census.hex("body", costume.body);
        census.hex("left_hand", costume.leftHand);
        census.hex("right_hand", costume.rightHand);
        census.integer("accessories", costume.accessories);
        for (int i = 0; i < costume.accessories && i < 8; i++)
        {
            string name = $"accessory[{i}]";
            census.hex(name, costume.accessory[i]);
        }
    }

    internal static void WritePersonality(CensusWriter census, Pub.AI.Personality p)
    {
        {
            Pub.AI.Personality.EvadeDodgeUseStruct s = p.evade_dodge;
            using CensusScope scope = new(census, "evade_dodge");
            census.real("evade_activate_range", s.evade_activate_range);
            WriteReals(census, "evade_dodge_style_weight", s.evade_dodge_style_weight, 4);
            census.real("evade_dodge_cone_angle", s.evade_dodge_cone_angle);
            census.real("evade_dodge_cone_angle_variance_percent", s.evade_dodge_cone_angle_variance_percent);
            census.real("evade_dodge_waggle_axis_cone_angle", s.evade_dodge_waggle_axis_cone_angle);
            census.real("evade_dodge_roll_angle", s.evade_dodge_roll_angle);
            census.real("evade_dodge_interval_time", s.evade_dodge_interval_time);
            census.real("evade_dodge_interval_time_variance_percent", s.evade_dodge_interval_time_variance_percent);
            census.real("evade_dodge_distance", s.evade_dodge_distance);
            census.real("evade_dodge_time", s.evade_dodge_time);
            census.real("evade_dodge_slide_throttle", s.evade_dodge_slide_throttle);
            census.real("evade_dodge_turn_throttle", s.evade_dodge_turn_throttle);
            census.real("evade_dodge_corkscrew_turn_throttle", s.evade_dodge_corkscrew_turn_throttle);
            census.real("evade_dodge_corkscrew_roll_throttle", s.evade_dodge_corkscrew_roll_throttle);
            census.flag("evade_dodge_corkscrew_roll_flip_direction", s.evade_dodge_corkscrew_roll_flip_direction);
            WriteReals(census, "evade_dodge_direction_weight", s.evade_dodge_direction_weight, 4);
        }
        {
            Pub.AI.Personality.EvadeBreakUseStruct s = p.evade_break;
            using CensusScope scope = new(census, "evade_break");
            census.real("evade_break_time", s.evade_break_time);
            census.real("evade_break_interval_time", s.evade_break_interval_time);
            census.real("evade_break_afterburner_delay", s.evade_break_afterburner_delay);
            census.real("evade_break_afterburner_delay_variance_percent", s.evade_break_afterburner_delay_variance_percent);
            WriteReals(census, "evade_break_direction_weight", s.evade_break_direction_weight, 4);
            census.real("evade_break_roll_throttle", s.evade_break_roll_throttle);
            census.real("evade_break_turn_throttle", s.evade_break_turn_throttle);
            WriteReals(census, "evade_break_style_weight", s.evade_break_style_weight, 3);
            census.real("evade_break_attempt_reverse_time", s.evade_break_attempt_reverse_time);
            census.real("evade_break_reverse_distance", s.evade_break_reverse_distance);
        }
        {
            Pub.AI.Personality.BuzzHeadTowardUseStruct s = p.buzz_head_toward;
            using CensusScope scope = new(census, "buzz_head_toward");
            census.real("buzz_max_time_to_head_away", s.buzz_max_time_to_head_away);
            WriteReals(census, "buzz_head_toward_style_weight", s.buzz_head_toward_style_weight, 3);
            census.real("buzz_min_distance_to_head_toward", s.buzz_min_distance_to_head_toward);
            census.real("buzz_min_distance_to_head_toward_variance_percent", s.buzz_min_distance_to_head_toward_variance_percent);
            census.real("buzz_head_toward_engine_throttle", s.buzz_head_toward_engine_throttle);
            census.real("buzz_head_toward_turn_throttle", s.buzz_head_toward_turn_throttle);
            census.real("buzz_head_toward_roll_throttle", s.buzz_head_toward_roll_throttle);
            census.flag("buzz_head_toward_roll_flip_direction", s.buzz_head_toward_roll_flip_direction);
            WriteReals(census, "buzz_dodge_direction_weight", s.buzz_dodge_direction_weight, 4);
            census.real("buzz_dodge_turn_throttle", s.buzz_dodge_turn_throttle);
            census.real("buzz_dodge_cone_angle", s.buzz_dodge_cone_angle);
            census.real("buzz_dodge_cone_angle_variance_percent", s.buzz_dodge_cone_angle_variance_percent);
            census.real("buzz_dodge_waggle_axis_cone_angle", s.buzz_dodge_waggle_axis_cone_angle);
            census.real("buzz_dodge_roll_angle", s.buzz_dodge_roll_angle);
            census.real("buzz_dodge_interval_time", s.buzz_dodge_interval_time);
            census.real("buzz_dodge_interval_time_variance_percent", s.buzz_dodge_interval_time_variance_percent);
            census.real("buzz_slide_throttle", s.buzz_slide_throttle);
            census.real("buzz_slide_interval_time", s.buzz_slide_interval_time);
            census.real("buzz_slide_interval_time_variance_percent", s.buzz_slide_interval_time_variance_percent);
        }
        {
            Pub.AI.Personality.BuzzPassByUseStruct s = p.buzz_pass_by;
            using CensusScope scope = new(census, "buzz_pass_by");
            WriteReals(census, "buzz_pass_by_style_weight", s.buzz_pass_by_style_weight, 3);
            census.real("buzz_distance_to_pass_by", s.buzz_distance_to_pass_by);
            census.real("buzz_pass_by_time", s.buzz_pass_by_time);
            census.flag("buzz_drop_bomb_on_pass_by", s.buzz_drop_bomb_on_pass_by);
            WriteReals(census, "buzz_break_direction_weight", s.buzz_break_direction_weight, 4);
            census.real("buzz_break_turn_throttle", s.buzz_break_turn_throttle);
            census.real("buzz_pass_by_roll_throttle", s.buzz_pass_by_roll_throttle);
        }
        {
            Pub.AI.Personality.TrailUseStruct s = p.trail;
            using CensusScope scope = new(census, "trail");
            census.real("trail_lock_cone_angle", s.trail_lock_cone_angle);
            census.real("trail_break_time", s.trail_break_time);
            census.real("trail_min_no_lock_time", s.trail_min_no_lock_time);
            census.real("trail_break_roll_throttle", s.trail_break_roll_throttle);
            census.flag("trail_break_afterburner", s.trail_break_afterburner);
            census.real("trail_max_turn_throttle", s.trail_max_turn_throttle);
            census.real("trail_distance", s.trail_distance);
        }
        {
            Pub.AI.Personality.StrafeUseStruct s = p.strafe;
            using CensusScope scope = new(census, "strafe");
            census.real("strafe_run_away_distance", s.strafe_run_away_distance);
            census.real("strafe_attack_throttle", s.strafe_attack_throttle);
            census.real("strafe_turn_throttle", s.strafe_turn_throttle);
        }
        {
            Pub.AI.Personality.EngineKillUseStruct s = p.engine_kill;
            using CensusScope scope = new(census, "engine_kill");
            census.real("engine_kill_search_time", s.engine_kill_search_time);
            census.real("engine_kill_face_time", s.engine_kill_face_time);
            census.real("engine_kill_use_afterburner", s.engine_kill_use_afterburner);
            census.real("engine_kill_afterburner_time", s.engine_kill_afterburner_time);
            census.real("engine_kill_max_target_distance", s.engine_kill_max_target_distance);
        }
        {
            Pub.AI.Personality.RepairUseStruct s = p.repair;
            using CensusScope scope = new(census, "repair");
            census.real("use_shield_repair_pre_delay", s.use_shield_repair_pre_delay);
            census.real("use_shield_repair_at_damage_percent", s.use_shield_repair_at_damage_percent);
            census.real("use_shield_repair_post_delay", s.use_shield_repair_post_delay);
            census.real("use_hull_repair_pre_delay", s.use_hull_repair_pre_delay);
            census.real("use_hull_repair_at_damage_percent", s.use_hull_repair_at_damage_percent);
            census.real("use_hull_repair_post_delay", s.use_hull_repair_post_delay);
        }
        {
            Pub.AI.Personality.GunUseStruct s = p.gun;
            using CensusScope scope = new(census, "gun");
            census.integer("fire_style", s.fire_style);
            census.real("gun_fire_interval_time", s.gun_fire_interval_time);
            census.real("gun_fire_interval_variance_percent", s.gun_fire_interval_variance_percent);
            census.real("gun_fire_burst_interval_time", s.gun_fire_burst_interval_time);
            census.real("gun_fire_burst_interval_variance_percent", s.gun_fire_burst_interval_variance_percent);
            census.real("gun_fire_no_burst_interval_time", s.gun_fire_no_burst_interval_time);
            census.real("gun_fire_accuracy_cone_angle", s.gun_fire_accuracy_cone_angle);
            census.real("gun_fire_accuracy_power", s.gun_fire_accuracy_power);
            census.real("gun_fire_accuracy_power_npc", s.gun_fire_accuracy_power_npc);
            census.real("gun_range_threshold", s.gun_range_threshold);
            census.real("gun_range_threshold_variance_percent", s.gun_range_threshold_variance_percent);
            census.real("gun_target_point_switch_time", s.gun_target_point_switch_time);
            census.real("auto_turret_interval_time", s.auto_turret_interval_time);
            census.real("auto_turret_burst_interval_time", s.auto_turret_burst_interval_time);
            census.real("auto_turret_no_burst_interval_time", s.auto_turret_no_burst_interval_time);
            census.real("auto_turret_burst_interval_variance_percent", s.auto_turret_burst_interval_variance_percent);
        }
        {
            Pub.AI.Personality.MineUseStruct s = p.mine;
            using CensusScope scope = new(census, "mine");
            census.real("mine_launch_cone_angle", s.mine_launch_cone_angle);
            census.real("mine_launch_range", s.mine_launch_range);
        }
        {
            Pub.AI.Personality.MissileUseStruct s = p.missile;
            using CensusScope scope = new(census, "missile");
            census.real("missile_launch_range", s.missile_launch_range);
            census.real("missile_launch_interval_time", s.missile_launch_interval_time);
            census.real("missile_launch_interval_variance_percent", s.missile_launch_interval_variance_percent);
            census.real("missile_launch_cone_angle", s.missile_launch_cone_angle);
            census.real("anti_cruise_missile_min_distance", s.anti_cruise_missile_min_distance);
            census.real("anti_cruise_missile_max_distance", s.anti_cruise_missile_max_distance);
            census.real("anti_cruise_missile_pre_fire_delay", s.anti_cruise_missile_pre_fire_delay);
            census.real("anti_cruise_missile_interval_time", s.anti_cruise_missile_interval_time);
        }
        {
            Pub.AI.Personality.DamageReactionStruct s = p.damage_reaction;
            using CensusScope scope = new(census, "damage_reaction");
            census.real("evade_break_damage_trigger_percent", s.evade_break_damage_trigger_percent);
            census.real("evade_dodge_more_damage_trigger_percent", s.evade_dodge_more_damage_trigger_percent);
            census.real("drop_mines_damage_trigger_percent", s.drop_mines_damage_trigger_percent);
            census.real("drop_mines_damage_trigger_time", s.drop_mines_damage_trigger_time);
            census.real("engine_kill_face_damage_trigger_percent", s.engine_kill_face_damage_trigger_percent);
            census.real("engine_kill_face_damage_trigger_time", s.engine_kill_face_damage_trigger_time);
            census.real("roll_damage_trigger_percent", s.roll_damage_trigger_percent);
            census.real("roll_damage_trigger_time", s.roll_damage_trigger_time);
            census.real("afterburner_damage_trigger_percent", s.afterburner_damage_trigger_percent);
            census.real("afterburner_damage_trigger_time", s.afterburner_damage_trigger_time);
            census.real("brake_reverse_damage_trigger_percent", s.brake_reverse_damage_trigger_percent);
            census.real("fire_missiles_damage_trigger_percent", s.fire_missiles_damage_trigger_percent);
            census.real("fire_missiles_damage_trigger_time", s.fire_missiles_damage_trigger_time);
            census.real("fire_guns_damage_trigger_percent", s.fire_guns_damage_trigger_percent);
            census.real("fire_guns_damage_trigger_time", s.fire_guns_damage_trigger_time);
        }
        {
            Pub.AI.Personality.MissileReactionStruct s = p.missile_reaction;
            using CensusScope scope = new(census, "missile_reaction");
            census.real("evade_break_missile_reaction_time", s.evade_break_missile_reaction_time);
            census.real("evade_slide_missile_reaction_time", s.evade_slide_missile_reaction_time);
            census.real("evade_afterburn_missile_reaction_time", s.evade_afterburn_missile_reaction_time);
            census.real("evade_missile_distance", s.evade_missile_distance);
        }
        {
            Pub.AI.Personality.CountermeasureUseStruct s = p.countermeasure;
            using CensusScope scope = new(census, "countermeasure");
            census.real("countermeasure_active_time", s.countermeasure_active_time);
            census.real("countermeasure_unactive_time", s.countermeasure_unactive_time);
        }
        {
            Pub.AI.Personality.FormationUseStruct s = p.formation;
            using CensusScope scope = new(census, "formation");
            census.real("force_attack_formation_active_time", s.force_attack_formation_active_time);
            census.real("force_attack_formation_unactive_time", s.force_attack_formation_unactive_time);
            census.real("break_formation_damage_trigger_percent", s.break_formation_damage_trigger_percent);
            census.real("break_formation_damage_trigger_time", s.break_formation_damage_trigger_time);
            census.real("break_apart_formation_damage_trigger_percent", s.break_apart_formation_damage_trigger_percent);
            census.real("break_apart_formation_damage_trigger_time", s.break_apart_formation_damage_trigger_time);
            census.real("break_formation_missile_reaction_time", s.break_formation_missile_reaction_time);
            census.real("break_apart_formation_missile_reaction_time", s.break_apart_formation_missile_reaction_time);
            census.flag("break_apart_formation_on_buzz_head_toward", s.break_apart_formation_on_buzz_head_toward);
            census.real("break_formation_on_buzz_head_toward_time", s.break_formation_on_buzz_head_toward_time);
            census.flag("regroup_formation_on_buzz_head_toward", s.regroup_formation_on_buzz_head_toward);
            census.flag("break_apart_formation_on_buzz_pass_by", s.break_apart_formation_on_buzz_pass_by);
            census.real("break_formation_on_buzz_pass_by_time", s.break_formation_on_buzz_pass_by_time);
            census.flag("regroup_formation_on_buzz_pass_by", s.regroup_formation_on_buzz_pass_by);
            census.flag("break_apart_formation_on_evade_dodge", s.break_apart_formation_on_evade_dodge);
            census.real("break_formation_on_evade_dodge_time", s.break_formation_on_evade_dodge_time);
            census.flag("regroup_formation_on_evade_dodge", s.regroup_formation_on_evade_dodge);
            census.flag("break_apart_formation_on_evade_break", s.break_apart_formation_on_evade_break);
            census.real("break_formation_on_evade_break_time", s.break_formation_on_evade_break_time);
            census.flag("regroup_formation_on_evade_break", s.regroup_formation_on_evade_break);
            census.integer("formation_exit_mode", s.formation_exit_mode);
            census.real("formation_exit_top_turn_break_away_throttle", s.formation_exit_top_turn_break_away_throttle);
            census.real("formation_exit_roll_outrun_throttle", s.formation_exit_roll_outrun_throttle);
            census.real("formation_exit_max_time", s.formation_exit_max_time);
            census.flag("leader_makes_me_tougher", s.leader_makes_me_tougher);
        }
        {
            Pub.AI.Personality.JobStruct s = p.job;
            using CensusScope scope = new(census, "job");
            census.integer("range_threshold", s.range_threshold);
            census.integer("scene_toughness_threshold", (long)s.scene_toughness_threshold);
            census.real("combat_drift_distance", s.combat_drift_distance);
            for (int i = 0; i < 13; i++)
            {
                using CensusScope order = new(census, $"attack_order[{i}]");
                census.integer("type", s.attack_order[i].type);
                if (s.attack_order[i].type == 12)
                {
                    break;
                }
                census.real("distance", s.attack_order[i].distance);
                census.hex("weapons", (uint)s.attack_order[i].weapons);
            }
            for (int i = 0; i < 8; i++)
            {
                string key = $"attack_subtarget_order[{i}]";
                census.integer(key, s.attack_subtarget_order[i]);
                if (s.attack_subtarget_order[i] == 7)
                {
                    break;
                }
            }
            census.flag("wait_for_leader_target", s.wait_for_leader_target);
            census.real("maximum_leader_target_distance", s.maximum_leader_target_distance);
            census.integer("field_targeting", s.field_targeting);
            census.hex("loot_preference", (uint)s.loot_preference);
            census.integer("loot_flee_threshold", (long)s.loot_flee_threshold);
            census.integer("wanted_good_count", s.wanted_good_count);
            for (int i = 0; i < s.wanted_good_count && i < 16; i++)
            {
                string key = $"wanted_good[{i}]";
                census.hex(key, s.wanted_goods[i]);
            }
            census.integer("flee_scene_threat_style", (long)s.flee_scene_threat_style);
            census.real("flee_when_hull_damaged_percent", s.flee_when_hull_damaged_percent);
            census.flag("flee_when_leader_flees_style", s.flee_when_leader_flees_style);
            census.flag("flee_no_weapons_style", s.flee_no_weapons_style);
            census.flag("allow_player_targeting", s.allow_player_targeting);
            census.real("scan_chance", s.scan_chance);
            census.flag("force_attack_formation", s.force_attack_formation);
            census.flag("force_attack_formation_used", s.force_attack_formation_used);
        }
    }

    internal static void CensusVoicesSection(CensusWriter census)
    {
        census.section("content.voice");
        CensusVoiceLines(census);

        List<VoiceInfo> voices = CensusVoices();
        for (int i = 0; i < voices.Count; i++)
        {
            using CensusScope scope = new(census, $"voice[{i}]");
            census.hex("voice", voices[i].voice);
            census.hex("flags", (uint)voices[i].flags);
            census.integer("lines", voices[i].lines.Count);
            foreach (var line in voices[i].lines)
            {
                string key = $"line 0x{line.Key:x8}";
                census.integer(key, line.Value);
            }
        }
        using CensusScope scope1 = new(census, "voice");
        census.integer("count", voices.Count);
    }

    internal static void CensusFormationSection(CensusWriter census)
    {
        census.section("content.formation");
        SortedDictionary<uint, Formation> formations = CensusFormations();
        foreach ((uint id, Formation formation) in formations)
        {
            using CensusScope scope = new(census, $"formation 0x{id:x8}");
            census.hex("id", formation.id.id);
            census.vector("pos", formation.pos);
            census.matrix("orient", formation.orient);
            census.integer("positions", formation.positions.Count);
            for (int i = 0; i < formation.positions.Count; i++)
            {
                using CensusScope element = new(census, $"pos[{i}]");
                census.vector("pos", formation.positions[i].pos);
                census.matrix("orient", formation.positions[i].orient);
                census.flag("player", formation.positions[i].player);
            }
        }
        using CensusScope scope1 = new(census, "formation");
        census.integer("count", formations.Count);
    }

    internal static void CensusPilotSection(CensusWriter census)
    {
        census.section("content.pilot");
        List<uint> ids = CensusPilotIds();
        foreach (uint id in ids)
        {
            Pub.AI.Personality personality = new();

            using CensusScope scope = new(census, $"pilot 0x{id:x8}");
            bool loaded = LoadPilotPersonality(id, personality);
            census.flag("loaded", loaded);
            WritePersonality(census, personality);
        }
        using CensusScope scope1 = new(census, "pilot");
        census.integer("count", ids.Count);
    }

    internal static void CensusNpcSection(CensusWriter census)
    {
        census.section("content.npc");
        foreach ((uint id, NpcShipArch arch) in ContentModule.Current.g_npc_ship_archs)
        {
            using CensusScope scope = new(census, $"npc_ship 0x{id:x8}");
            census.hex("nickname", arch.nickname.id);
            census.hex("ship_archetype", arch.ship_arch);
            census.hex("loadout", arch.loadout);
            census.hex("pilot", arch.pilot.id);
            census.integer("state_graph", arch.state_graph);
            WriteIdList(census, "npc_class", arch.npc_class);
            census.integer("level", arch.level);
        }
        {
            using CensusScope scope = new(census, "npc_ship");
            census.integer("count", ContentModule.Current.g_npc_ship_archs.Count);
        }

        foreach ((uint id, NpcCharacter npc) in ContentModule.Current.g_npc_characters)
        {
            using CensusScope scope = new(census, $"npc_character 0x{id:x8}");
            WriteCostume(census, "costume", npc.costume);
            census.hex("voice", npc.voice);
            census.integer("individual_name", npc.individual_name);
            census.hex("affiliation", npc.affiliation);
            census.hex("nickname", npc.nickname.id);
        }
        using CensusScope scope1 = new(census, "npc_character");
        census.integer("count", ContentModule.Current.g_npc_characters.Count);
    }

    internal static void WriteNameRange(CensusWriter census, string? key, NameRange range)
    {
        using CensusScope scope = new(census, key);
        census.integer("count", range.count);
        census.integer("ranges", range.ranges.Count);
        for (int i = 0; i < range.ranges.Count; i++)
        {
            using CensusScope element = new(census, $"[{i}]");
            census.integer("first", range.ranges[i].First);
            census.integer("last", range.ranges[i].Last);
        }
    }

    internal static void CensusFactionSection(CensusWriter census)
    {
        census.section("content.faction");
        VectorSet<uint> groups = GetFactionGroups();
        foreach (uint group in groups)
        {
            using CensusScope scope = new(census, $"faction 0x{group:x8}");
            FactionProps? props = FindFactionProps(group);
            census.flag("has_props", props != null);
            if (props != null)
            {
                using CensusScope propsScope = new(census, "props");
                census.text("msg_id_prefix", props.CommReferrable_state.msgIdPrefix);
                WriteIdList(census, "npc_ship", props.npc_ships);
                census.integer("jump_preference", props.jump_preference);
                {
                    using CensusScope scan = new(census, "scan");
                    census.integer("cargo", props.scan.cargo.Count);
                    for (int i = 0; i < props.scan.cargo.Count; i++)
                    {
                        using CensusScope element = new(census, $"cargo[{i}]");
                        census.hex("archetype", props.scan.cargo[i].archetype);
                        census.integer("level", props.scan.cargo[i].level);
                    }
                    census.real("chance", props.scan.chance);
                    census.flag("announce", props.scan.announce);
                }
                WriteIdList(census, "good", props.goods);
                census.integer("legality", props.legality);
                census.flag("singular", props.singular);
                {
                    using CensusScope formations = new(census, "formation");
                    census.integer("count", props.formations.Count);
                    foreach (var formation in props.formations)
                    {
                        string key = $"0x{formation.Key:x8}";
                        census.hex(key, formation.Value);
                    }
                }
                {
                    using CensusScope costumes = new(census, "space_costume");
                    census.integer("count", props.costumes.Count);
                    for (int i = 0; i < props.costumes.Count; i++)
                    {
                        string key = $"[{i}]";
                        WriteCostume(census, key, props.costumes[i]);
                    }
                }
                WriteIdList(census, "voice", props.voices);
                census.integer("mc_costume", props.mc_costume);
            }

            FactionNames? names = FindFactionNames(group);
            census.flag("has_names", names != null);
            if (names != null)
            {
                using CensusScope namesScope = new(census, "names");
                census.hex("group", names.group);
                WriteNameRange(census, "firstname_female", names.female_names);
                WriteNameRange(census, "firstname_male", names.male_names);
                WriteNameRange(census, "lastname", names.last_names);
                WriteNameRange(census, "formation_desig", names.formation_desigs);
                WriteNameRange(census, "large_ship_names", names.large_ship_names);
                census.integer("large_ship_desig", names.large_ship_desig);
                census.integer("short_name", names.short_name);
                for (int i = 0; i < 3; i++)
                {
                    string key = $"rank_desig[{i}]";
                    census.integer(key, names.rank_desigs[i]);
                }
                for (int i = 0; i < 8; i++)
                {
                    string key = $"text[{i}]";
                    census.integer(key, names.texts[i]);
                }
                census.integer("middle_rank", names.middle_rank);
                census.integer("high_rank", names.high_rank);
                census.integer("large_ships_used", names.large_ships_used.Count);
                census.integer("names_used", names.names_used.Count);
                census.integer("formations_used", names.formations_used.Count);
            }
        }
        using CensusScope scope1 = new(census, "faction");
        census.integer("count", groups.Count);
    }

    internal static void CensusShipClassSection(CensusWriter census)
    {
        census.section("content.ship_class");
        SortedDictionary<uint, VectorSet<uint>> classes = CensusShipClasses();
        foreach ((uint id, VectorSet<uint> members) in classes)
        {
            WriteIdList(census, $"ship_class 0x{id:x8}", members);
        }
        {
            using CensusScope scope = new(census, "ship_class");
            census.integer("count", classes.Count);
        }

        SortedDictionary<uint, List<uint>> properties = CensusShipProperties();
        foreach ((uint archetype, List<uint> properties_of) in properties)
        {
            WriteIdList(census, $"ship_property 0x{archetype:x8}", properties_of);
        }
        using CensusScope scope1 = new(census, "ship_property");
        census.integer("count", properties.Count);
    }

    internal static void CensusLootSection(CensusWriter census)
    {
        census.section("content.loot");
        for (int i = 0; i < ContentModule.Current.g_loot_props.Count; i++)
        {
            LootProps loot = ContentModule.Current.g_loot_props[i];
            using CensusScope scope = new(census, $"loot_props[{i}]");
            census.hex("nickname", loot.nickname.id);
            census.real("drop_chance", loot.drop_chance);
            census.integer("min_worth", loot.min_worth);
            census.integer("worth_mult", loot.worth_mult);
            census.integer("min_drop", loot.min_drop);
            census.integer("max_drop", loot.max_drop);
            census.integer("max_drop_large", loot.max_drop_large);
        }
        {
            using CensusScope scope = new(census, "loot_props");
            census.integer("count", ContentModule.Current.g_loot_props.Count);
        }
        for (int i = 0; i < ContentModule.Current.g_phantom_loot.Count; i++)
        {
            PhantomLoot loot = ContentModule.Current.g_phantom_loot[i];
            using CensusScope scope = new(census, $"phantom_loot[{i}]");
            census.hex("nickname", loot.nickname.id);
            census.integer("min_toughness", loot.min_toughness);
            census.integer("max_toughness", loot.max_toughness);
            census.real("chance", loot.chance);
            census.integer("min_drop", loot.min_drop);
            census.integer("max_drop", loot.max_drop);
        }
        using CensusScope scope1 = new(census, "phantom_loot");
        census.integer("count", ContentModule.Current.g_phantom_loot.Count);
    }

    internal static void CensusScriptSection(CensusWriter census)
    {
        census.section("content.generic_script");
        for (int segment = 0; segment < SCRIPT_SEGMENT_COUNT; segment++)
        {
            for (int gender = 0; gender < 2; gender++)
            {
                for (int posture = 0; posture < 2; posture++)
                {
                    List<string> scripts = CensusGenericScripts(segment, gender, posture);
                    using CensusScope scope = new(census, $"generic_script[{segment}][{gender}][{posture}]");
                    census.integer("count", scripts.Count);
                    for (int i = 0; i < scripts.Count; i++)
                    {
                        string key = $"[{i}]";
                        census.text(key, scripts[i]);
                    }
                }
            }
        }

        SortedDictionary<uint, List<string>> exclusions = CensusGcsExclusions();
        foreach ((uint voice, List<string> scripts) in exclusions)
        {
            using CensusScope scope = new(census, $"gcs_exclusion 0x{voice:x8}");
            census.integer("count", scripts.Count);
            for (int i = 0; i < scripts.Count; i++)
            {
                string key = $"[{i}]";
                census.text(key, scripts[i]);
            }
        }
        using CensusScope scope1 = new(census, "gcs_exclusion");
        census.integer("count", exclusions.Count);
    }

    internal static void CensusRankSection(CensusWriter census)
    {
        census.section("content.rank");
        List<ToughnessPoint> scale = CensusToughnessScale();
        {
            using CensusScope scope = new(census, "toughness_scale");
            census.integer("count", scale.Count);
            for (int i = 0; i < scale.Count; i++)
            {
                using CensusScope element = new(census, $"[{i}]");
                census.integer("worth", scale[i].worth);
                census.integer("rank", scale[i].rank);
            }
        }

        List<RankDifficulty> difficulties = CensusRankDifficulties();
        using CensusScope scope1 = new(census, "rank_difficulty");
        census.integer("count", difficulties.Count);
        for (int i = 0; i < difficulties.Count; i++)
        {
            using CensusScope element = new(census, $"[{i}]");
            census.integer("state", difficulties[i].state);
            census.real("difficulty", difficulties[i].difficulty);
        }
    }

    internal static void CensusMissionBaseSection(CensusWriter census)
    {
        census.section("content.mbase");
        int count = 0;
        for (Universe.IBase? universeBase = Universe.GetFirstBase(); universeBase != null; universeBase = Universe.GetNextBase())
        {
            BaseInfo? @base = FindBaseInfo(universeBase.get_id());
            if (@base == null)
            {
                continue;
            }
            count++;
            using CensusScope scope = new(census, $"mbase 0x{universeBase.get_id():x8}");
            census.hex("base", @base.@base);
            census.text("msg_id_prefix", @base.CommReferrable_state.msgIdPrefix);
            census.integer("users", @base.users);
            census.hex("local_faction", @base.local_faction);
            census.integer("min_offers", @base.offers.min_offers);
            census.integer("max_offers", @base.offers.max_offers);
            census.integer("rooms", @base.rooms.Count);
            census.integer("npcs", @base.npcs.Count);
            census.integer("mrooms", @base.mrooms.Count);

            using CensusScope factions = new(census, "faction");
            census.integer("count", @base.factions.Count);
            for (int i = 0; i < @base.factions.Count; i++)
            {
                BaseFaction faction = @base.factions[i].value;
                using CensusScope element = new(census, $"[{i}]");
                census.real("weight", @base.factions[i].weight);
                census.hex("faction", faction.faction);
                WriteIdList(census, "npc", faction.npcs);
                census.integer("missions", faction.missions.Count);
                for (int m = 0; m < faction.missions.Count; m++)
                {
                    using CensusScope mission = new(census, $"mission[{m}]");
                    census.real("weight", faction.missions[m].weight);
                    census.real("min_difficulty", faction.missions[m].value.min_difficulty);
                    census.real("max_difficulty", faction.missions[m].value.max_difficulty);
                    census.text("type", faction.missions[m].value.type);
                }
            }
        }
        using CensusScope scope1 = new(census, "mbase");
        census.integer("count", count);
    }

    internal static readonly ImmutableArray<string?> CensusSystemSection_TABLES = ["shortest_path", "legal_path", "illegal_path"];

    internal static void CensusSystemSection(CensusWriter census)
    {
        census.section("content.system");
        WriteIdList(census, "system_info", new List<uint>(GetSystemInfos().Keys));

        WriteIdList(census, "npc_locked_gate", ContentModule.Current.npc_locked_gates);
        {
            using CensusScope scope = new(census, "locked_gate");
            census.integer("count", ContentModule.Current.locked_gates.Count);
            for (int i = 0; i < ContentModule.Current.locked_gates.Count; i++)
            {
                using CensusScope element = new(census, $"[{i}]");
                census.hex("gate", ContentModule.Current.locked_gates[i].gate);
                WriteIdList(census, "client", ContentModule.Current.locked_gates[i].clients);
            }
        }

        for (int type = 0; type < 3; type++)
        {
            SortedDictionary<uint, SortedDictionary<uint, List<uint>>>? table = GetSystemPathTable(type);
            using CensusScope scope = new(census, CensusSystemSection_TABLES[type]);
            census.integer("count", table != null ? (long)table.Count : -1);
            if (table == null)
            {
                continue;
            }
            foreach (KeyValuePair<uint, SortedDictionary<uint, List<uint>>> @from in table)
            {
                foreach (KeyValuePair<uint, List<uint>> to in @from.Value)
                {
                    string path = "";
                    foreach (uint system in to.Value)
                    {
                        path += path.Length == 0 ? $"{system:x8}" : $" {system:x8}";
                    }
                    string key = $"0x{@from.Key:x8} 0x{to.Key:x8}";
                    census.text(key, path);
                }
            }
        }
    }

    internal static void CensusVignetteSection(CensusWriter census)
    {
        census.section("content.vignette");
        {
            using CensusScope scope = new(census, "money");
            census.integer("count", ContentModule.Current.difficulty_money.Count);
            int index = 0;
            foreach (KeyValuePair<float, int> entry in ContentModule.Current.difficulty_money)
            {
                using CensusScope element = new(census, $"[{index++}]");
                census.real("difficulty", entry.Key);
                census.integer("money", entry.Value);
            }
        }
        {
            using CensusScope scope = new(census, "rank_difficulty");
            census.integer("count", ContentModule.Current.rank_difficulty.Count);
            foreach (KeyValuePair<int, List<float>> entry in ContentModule.Current.rank_difficulty)
            {
                using CensusScope element = new(census, Invariant($"rank {entry.Key}"));
                census.integer("count", entry.Value.Count);
                for (int i = 0; i < entry.Value.Count; i++)
                {
                    string key = $"[{i}]";
                    census.real(key, entry.Value[i]);
                }
            }
        }

        census.real("bonus_loot.chance", GetBonusLootChance());
        SortedDictionary<uint, List<(BonusLoot loot, float weight)>> bonus = CensusBonusLoot();
        foreach ((uint group, List<(BonusLoot loot, float weight)> group_loots) in bonus)
        {
            using CensusScope scope = new(census, $"bonus_loot 0x{group:x8}");
            census.integer("count", group_loots.Count);
            for (int i = 0; i < group_loots.Count; i++)
            {
                BonusLoot loot = group_loots[i].loot;
                using CensusScope element = new(census, $"[{i}]");
                census.real("weight", group_loots[i].weight);
                census.hex("archetype", loot.archetype);
                census.integer("min_count", loot.min_count);
                census.integer("max_count", loot.max_count);
                census.real("min_difficulty", loot.min_difficulty);
                census.real("max_difficulty", loot.max_difficulty);
            }
        }
        {
            using CensusScope scope = new(census, "bonus_loot");
            census.integer("count", bonus.Count);
        }

        SortedDictionary<uint, SolarFormation> formations = GetSolarFormations();
        foreach ((uint id, SolarFormation formation) in formations)
        {
            using CensusScope scope = new(census, $"solar_formation 0x{id:x8}");
            census.hex("nickname", formation.nickname.id);
            census.integer("type", formation.type);
            census.integer("entries", formation.entries.Count);
            for (int i = 0; i < formation.entries.Count; i++)
            {
                SolarFormationEntry item = formation.entries[i];
                using CensusScope element = new(census, $"entry[{i}]");
                census.flag("required", item.required);
                census.vector("pos", item.xform.Translation);
                census.matrix("orient", item.xform.Orientation);
                census.integer("kind", item.kind);
            }
        }
        {
            using CensusScope scope = new(census, "solar_formation");
            census.integer("count", formations.Count);
        }

        SortedDictionary<uint, KillableSolar> solars = CensusKillableSolars();
        foreach ((uint id, KillableSolar solar) in solars)
        {
            using CensusScope scope = new(census, $"killable_solar 0x{id:x8}");
            census.hex("nickname", solar.nickname.id);
            census.integer("kind", solar.kind);
            census.integer("string_id", solar.string_id);
            census.flag("all_factions", solar.all_factions);
            WriteIdList(census, "faction", solar.factions);
            census.hex("archetype", solar.archetype);
            census.hex("loadout", solar.loadout);
            census.real("min_hit_points", solar.min_hit_points);
            census.real("max_hit_points", solar.max_hit_points);
            census.real("min_difficulty", solar.min_difficulty);
            census.real("max_difficulty", solar.max_difficulty);
            census.hex("zone_types", (uint)solar.zone_types);
            census.integer("pilot_choices", solar.pilot_choices);
        }
        {
            using CensusScope scope = new(census, "killable_solar");
            census.integer("count", solars.Count);
        }

        List<VignetteCriticalLoot> loots = CensusCriticalLoot();
        for (int i = 0; i < loots.Count; i++)
        {
            VignetteCriticalLoot loot = loots[i];
            using CensusScope scope = new(census, $"critical_loot[{i}]");
            census.integer("name", loot.name);
            census.hex("archetype", loot.archetype);
            WriteIdList(census, "type", loot.types);
            census.flag("all_factions", loot.all_factions);
            WriteIdList(census, "faction", loot.factions);
        }
        {
            using CensusScope scope = new(census, "critical_loot");
            census.integer("count", loots.Count);
        }

        CensusVignetteTree(census);
    }
}
