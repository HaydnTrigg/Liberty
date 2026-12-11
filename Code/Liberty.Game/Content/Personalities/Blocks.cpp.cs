
namespace Liberty.Game.Content;
using System;
using System.Collections.Immutable;
using static Liberty.Game.Content.Blocks_cpp;

public static partial class Globals
{
    public static void ReadEvadeDodgeBlock(INI_Reader ini, Pub.AI.Personality.EvadeDodgeUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("evade_activate_range"))
            {
                block.evade_activate_range = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_cone_angle"))
            {
                block.evade_dodge_cone_angle = ReadAngle(ini);
            }
            else if (ini.is_value("evade_dodge_cone_angle_variance_percent"))
            {
                block.evade_dodge_cone_angle_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_waggle_axis_cone_angle"))
            {
                block.evade_dodge_waggle_axis_cone_angle = ReadAngle(ini);
            }
            else if (ini.is_value("evade_dodge_roll_angle"))
            {
                block.evade_dodge_roll_angle = ReadAngle(ini);
            }
            else if (ini.is_value("evade_dodge_interval_time"))
            {
                block.evade_dodge_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_interval_time_variance_percent"))
            {
                block.evade_dodge_interval_time_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_distance"))
            {
                block.evade_dodge_distance = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_time"))
            {
                block.evade_dodge_time = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_slide_throttle"))
            {
                block.evade_dodge_slide_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_turn_throttle"))
            {
                block.evade_dodge_turn_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_corkscrew_roll_throttle"))
            {
                block.evade_dodge_corkscrew_roll_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_corkscrew_roll_flip_direction"))
            {
                block.evade_dodge_corkscrew_roll_flip_direction = ReadBool(ini);
            }
            else if (ini.is_value("evade_dodge_corkscrew_turn_throttle"))
            {
                block.evade_dodge_corkscrew_turn_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_direction_weight"))
            {
                ReadWeight(ini, DIRECTIONS, block.evade_dodge_direction_weight);
            }
            else if (ini.is_value("evade_dodge_style_weight"))
            {
                ReadWeight(ini, EVADE_DODGE_STYLES, block.evade_dodge_style_weight);
            }
        }
    }

    public static void ReadEvadeBreakBlock(INI_Reader ini, Pub.AI.Personality.EvadeBreakUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("evade_break_time"))
            {
                block.evade_break_time = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_break_interval_time"))
            {
                block.evade_break_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_break_afterburner_delay"))
            {
                block.evade_break_afterburner_delay = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_break_afterburner_delay_variance_percent"))
            {
                block.evade_break_afterburner_delay_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_break_direction_weight"))
            {
                ReadWeight(ini, DIRECTIONS, block.evade_break_direction_weight);
            }
            else if (ini.is_value("evade_break_roll_throttle"))
            {
                block.evade_break_roll_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_break_turn_throttle"))
            {
                block.evade_break_turn_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_break_style_weight"))
            {
                ReadWeight(ini, EVADE_BREAK_STYLES, block.evade_break_style_weight);
            }
            else if (ini.is_value("evade_break_attempt_reverse_time"))
            {
                block.evade_break_attempt_reverse_time = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_break_reverse_distance"))
            {
                block.evade_break_reverse_distance = ini.get_value_float(0);
            }
        }
    }

    public static void ReadBuzzHeadTowardBlock(INI_Reader ini, Pub.AI.Personality.BuzzHeadTowardUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("buzz_head_toward_style_weight"))
            {
                ReadWeight(ini, BUZZ_HEAD_TOWARD_STYLES, block.buzz_head_toward_style_weight);
            }
            else if (ini.is_value("buzz_min_distance_to_head_toward"))
            {
                block.buzz_min_distance_to_head_toward = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_min_distance_to_head_toward_variance_percent"))
            {
                block.buzz_min_distance_to_head_toward_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_max_time_to_head_away"))
            {
                block.buzz_max_time_to_head_away = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_head_toward_engine_throttle"))
            {
                block.buzz_head_toward_engine_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_head_toward_turn_throttle"))
            {
                block.buzz_head_toward_turn_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_head_toward_roll_throttle"))
            {
                block.buzz_head_toward_roll_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_head_toward_roll_flip_direction"))
            {
                block.buzz_head_toward_roll_flip_direction = ReadBool(ini);
            }
            else if (ini.is_value("buzz_slide_throttle"))
            {
                block.buzz_slide_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_slide_interval_time"))
            {
                block.buzz_slide_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_slide_interval_time_variance_percent"))
            {
                block.buzz_slide_interval_time_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_dodge_direction_weight"))
            {
                ReadWeight(ini, DIRECTIONS, block.buzz_dodge_direction_weight);
            }
            else if (ini.is_value("buzz_dodge_turn_throttle"))
            {
                block.buzz_dodge_turn_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_dodge_cone_angle"))
            {
                block.buzz_dodge_cone_angle = ReadAngle(ini);
            }
            else if (ini.is_value("buzz_dodge_cone_angle_variance_percent"))
            {
                block.buzz_dodge_cone_angle_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_dodge_waggle_axis_cone_angle"))
            {
                block.buzz_dodge_waggle_axis_cone_angle = ReadAngle(ini);
            }
            else if (ini.is_value("buzz_dodge_roll_angle"))
            {
                block.buzz_dodge_roll_angle = ReadAngle(ini);
            }
            else if (ini.is_value("buzz_dodge_interval_time"))
            {
                block.buzz_dodge_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_dodge_interval_time_variance_percent"))
            {
                block.buzz_dodge_interval_time_variance_percent = ini.get_value_float(0);
            }
        }
    }

    public static void ReadBuzzPassByBlock(INI_Reader ini, Pub.AI.Personality.BuzzPassByUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("buzz_pass_by_style_weight"))
            {
                ReadWeight(ini, BUZZ_PASS_BY_STYLES, block.buzz_pass_by_style_weight);
            }
            else if (ini.is_value("buzz_distance_to_pass_by"))
            {
                block.buzz_distance_to_pass_by = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_pass_by_time"))
            {
                block.buzz_pass_by_time = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_break_direction_weight"))
            {
                ReadWeight(ini, DIRECTIONS, block.buzz_break_direction_weight);
            }
            else if (ini.is_value("buzz_break_direction_cone_angle"))
            {
            }
            else if (ini.is_value("buzz_break_turn_throttle"))
            {
                block.buzz_break_turn_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_pass_by_roll_throttle"))
            {
                block.buzz_pass_by_roll_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("buzz_drop_bomb_on_pass_by"))
            {
                block.buzz_drop_bomb_on_pass_by = ReadBool(ini);
            }
        }
    }

    public static void ReadTrailBlock(INI_Reader ini, Pub.AI.Personality.TrailUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("trail_lock_cone_angle"))
            {
                block.trail_lock_cone_angle = ReadAngle(ini);
            }
            else if (ini.is_value("trail_break_time"))
            {
                block.trail_break_time = ini.get_value_float(0);
            }
            else if (ini.is_value("trail_min_no_lock_time"))
            {
                block.trail_min_no_lock_time = ini.get_value_float(0);
            }
            else if (ini.is_value("trail_break_roll_throttle"))
            {
                block.trail_break_roll_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("trail_break_afterburner"))
            {
                block.trail_break_afterburner = ReadBool(ini);
            }
            else if (ini.is_value("trail_max_turn_throttle"))
            {
                block.trail_max_turn_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("trail_distance"))
            {
                block.trail_distance = ini.get_value_float(0);
            }
        }
    }

    public static void ReadStrafeBlock(INI_Reader ini, Pub.AI.Personality.StrafeUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("strafe_run_away_distance"))
            {
                block.strafe_run_away_distance = ini.get_value_float(0);
            }
            else if (ini.is_value("strafe_attack_throttle"))
            {
                block.strafe_attack_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("strafe_turn_throttle"))
            {
                block.strafe_turn_throttle = ini.get_value_float(0);
            }
        }
    }

    public static void ReadEngineKillBlock(INI_Reader ini, Pub.AI.Personality.EngineKillUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("engine_kill_search_time"))
            {
                block.engine_kill_search_time = ini.get_value_float(0);
            }
            else if (ini.is_value("engine_kill_face_time"))
            {
                block.engine_kill_face_time = ini.get_value_float(0);
            }
            else if (ini.is_value("engine_kill_use_afterburner"))
            {
                block.engine_kill_use_afterburner = ReadBool(ini) ? 1.0f : 0.0f;
            }
            else if (ini.is_value("engine_kill_afterburner_time"))
            {
                block.engine_kill_afterburner_time = ini.get_value_float(0);
            }
            else if (ini.is_value("engine_kill_max_target_distance"))
            {
                block.engine_kill_max_target_distance = ini.get_value_float(0);
            }
        }
    }

    public static void ReadRepairBlock(INI_Reader ini, Pub.AI.Personality.RepairUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("use_shield_repair_pre_delay"))
            {
                block.use_shield_repair_pre_delay = ini.get_value_float(0);
            }
            else if (ini.is_value("use_shield_repair_post_delay"))
            {
                block.use_shield_repair_post_delay = ini.get_value_float(0);
            }
            else if (ini.is_value("use_shield_repair_at_damage_percent"))
            {
                block.use_shield_repair_at_damage_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("use_hull_repair_pre_delay"))
            {
                block.use_hull_repair_pre_delay = ini.get_value_float(0);
            }
            else if (ini.is_value("use_hull_repair_post_delay"))
            {
                block.use_hull_repair_post_delay = ini.get_value_float(0);
            }
            else if (ini.is_value("use_hull_repair_at_damage_percent"))
            {
                block.use_hull_repair_at_damage_percent = ini.get_value_float(0);
            }
        }
    }

    public static void ReadGunBlock(INI_Reader ini, Pub.AI.Personality.GunUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("gun_fire_interval_time"))
            {
                block.gun_fire_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_fire_interval_variance_percent"))
            {
                block.gun_fire_interval_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_fire_burst_interval_time"))
            {
                block.gun_fire_burst_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_fire_burst_interval_variance_percent"))
            {
                block.gun_fire_burst_interval_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("auto_turret_burst_interval_variance_percent"))
            {
                block.auto_turret_burst_interval_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_fire_no_burst_interval_time"))
            {
                block.gun_fire_no_burst_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_fire_accuracy_cone_angle"))
            {
                block.gun_fire_accuracy_cone_angle = ReadAngle(ini);
            }
            else if (ini.is_value("gun_fire_accuracy_power"))
            {
                block.gun_fire_accuracy_power = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_fire_accuracy_power_npc"))
            {
                block.gun_fire_accuracy_power_npc = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_target_point_switch_time"))
            {
                block.gun_target_point_switch_time = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_range_threshold"))
            {
                block.gun_range_threshold = ini.get_value_float(0);
            }
            else if (ini.is_value("gun_range_threshold_variance_percent"))
            {
                block.gun_range_threshold_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("auto_turret_interval_time"))
            {
                block.auto_turret_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("auto_turret_burst_interval_time"))
            {
                block.auto_turret_burst_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("auto_turret_no_burst_interval_time"))
            {
                block.auto_turret_no_burst_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("fire_style"))
            {
                int style = 1;
                FindName(FIRE_STYLES, ini.get_value_string(), ref style);
                block.fire_style = style;
            }
        }
    }

    public static void ReadMineBlock(INI_Reader ini, Pub.AI.Personality.MineUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("mine_launch_interval"))
            {
            }
            else if (ini.is_value("mine_launch_cone_angle"))
            {
                block.mine_launch_cone_angle = ReadAngle(ini);
            }
            else if (ini.is_value("mine_launch_range"))
            {
                block.mine_launch_range = ini.get_value_float(0);
            }
        }
    }

    public static void ReadMissileBlock(INI_Reader ini, Pub.AI.Personality.MissileUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("missile_launch_range"))
            {
                block.missile_launch_range = ini.get_value_float(0);
            }
            else if (ini.is_value("missile_launch_allow_out_of_range"))
            {
            }
            else if (ini.is_value("missile_launch_interval_time"))
            {
                block.missile_launch_interval_time = ini.get_value_float(0);
            }
            else if (ini.is_value("missile_launch_interval_variance_percent"))
            {
                block.missile_launch_interval_variance_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("missile_launch_cone_angle"))
            {
                block.missile_launch_cone_angle = ReadAngle(ini);
            }
            else if (ini.is_value("anti_cruise_missile_min_distance"))
            {
                block.anti_cruise_missile_min_distance = ini.get_value_float(0);
            }
            else if (ini.is_value("anti_cruise_missile_max_distance"))
            {
                block.anti_cruise_missile_max_distance = ini.get_value_float(0);
            }
            else if (ini.is_value("anti_cruise_missile_pre_fire_delay"))
            {
                block.anti_cruise_missile_pre_fire_delay = ini.get_value_float(0);
            }
            else if (ini.is_value("anti_cruise_missile_interval_time"))
            {
                block.anti_cruise_missile_interval_time = ini.get_value_float(0);
            }
        }
    }

    public static void ReadDamageReactionBlock(INI_Reader ini, Pub.AI.Personality.DamageReactionStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("evade_break_damage_trigger_percent"))
            {
                block.evade_break_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_dodge_more_damage_trigger_percent"))
            {
                block.evade_dodge_more_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("drop_mines_damage_trigger_percent"))
            {
                block.drop_mines_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("drop_mines_damage_trigger_time"))
            {
                block.drop_mines_damage_trigger_time = ini.get_value_float(0);
            }
            else if (ini.is_value("engine_kill_face_damage_trigger_percent"))
            {
                block.engine_kill_face_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("engine_kill_face_damage_trigger_time"))
            {
                block.engine_kill_face_damage_trigger_time = ini.get_value_float(0);
            }
            else if (ini.is_value("roll_damage_trigger_percent"))
            {
                block.roll_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("roll_damage_trigger_time"))
            {
                block.roll_damage_trigger_time = ini.get_value_float(0);
            }
            else if (ini.is_value("afterburner_damage_trigger_percent"))
            {
                block.afterburner_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("afterburner_damage_trigger_time"))
            {
                block.afterburner_damage_trigger_time = ini.get_value_float(0);
            }
            else if (ini.is_value("brake_reverse_damage_trigger_percent"))
            {
                block.brake_reverse_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("fire_guns_damage_trigger_percent"))
            {
                block.fire_guns_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("fire_guns_damage_trigger_time"))
            {
                block.fire_guns_damage_trigger_time = ini.get_value_float(0);
            }
            else if (ini.is_value("fire_missiles_damage_trigger_percent"))
            {
                block.fire_missiles_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("fire_missiles_damage_trigger_time"))
            {
                block.fire_missiles_damage_trigger_time = ini.get_value_float(0);
            }
        }
    }

    public static void ReadMissileReactionBlock(INI_Reader ini, Pub.AI.Personality.MissileReactionStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("evade_missile_distance"))
            {
                block.evade_missile_distance = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_break_missile_reaction_time"))
            {
                block.evade_break_missile_reaction_time = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_slide_missile_reaction_time"))
            {
                block.evade_slide_missile_reaction_time = ini.get_value_float(0);
            }
            else if (ini.is_value("evade_afterburn_missile_reaction_time"))
            {
                block.evade_afterburn_missile_reaction_time = ini.get_value_float(0);
            }
        }
    }

    public static void ReadCountermeasureBlock(INI_Reader ini, Pub.AI.Personality.CountermeasureUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("countermeasure_active_time"))
            {
                block.countermeasure_active_time = ini.get_value_float(0);
            }
            else if (ini.is_value("countermeasure_unactive_time"))
            {
                block.countermeasure_unactive_time = ini.get_value_float(0);
            }
        }
    }

    public static void ReadFormationBlock(INI_Reader ini, Pub.AI.Personality.FormationUseStruct block, ref ID_String nickname)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("force_attack_formation_active_time"))
            {
                block.force_attack_formation_active_time = ini.get_value_float(0);
            }
            else if (ini.is_value("force_attack_formation_unactive_time"))
            {
                block.force_attack_formation_unactive_time = ini.get_value_float(0);
            }
            else if (ini.is_value("break_formation_damage_trigger_percent"))
            {
                block.break_formation_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("break_formation_damage_trigger_time"))
            {
                block.break_formation_damage_trigger_time = ini.get_value_float(0);
            }
            else if (ini.is_value("break_apart_formation_damage_trigger_percent"))
            {
                block.break_apart_formation_damage_trigger_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("break_apart_formation_damage_trigger_time"))
            {
                block.break_apart_formation_damage_trigger_time = ini.get_value_float(0);
            }
            else if (ini.is_value("break_formation_missile_reaction_time"))
            {
                block.break_formation_missile_reaction_time = ini.get_value_float(0);
            }
            else if (ini.is_value("break_apart_formation_missile_reaction_time"))
            {
                block.break_apart_formation_missile_reaction_time = ini.get_value_float(0);
            }
            else if (ini.is_value("break_apart_formation_on_buzz_head_toward"))
            {
                block.break_apart_formation_on_buzz_head_toward = ReadBool(ini);
            }
            else if (ini.is_value("break_formation_on_buzz_head_toward_time"))
            {
                block.break_formation_on_buzz_head_toward_time = ini.get_value_float(0);
            }
            else if (ini.is_value("regroup_formation_on_buzz_head_toward"))
            {
                block.regroup_formation_on_buzz_head_toward = ReadBool(ini);
            }
            else if (ini.is_value("break_apart_formation_on_buzz_pass_by"))
            {
                block.break_apart_formation_on_buzz_pass_by = ReadBool(ini);
            }
            else if (ini.is_value("break_formation_on_buzz_pass_by_time"))
            {
                block.break_formation_on_buzz_pass_by_time = ini.get_value_float(0);
            }
            else if (ini.is_value("regroup_formation_on_buzz_pass_by"))
            {
                block.regroup_formation_on_buzz_pass_by = ReadBool(ini);
            }
            else if (ini.is_value("break_apart_formation_on_evade_dodge"))
            {
                block.break_apart_formation_on_evade_dodge = ReadBool(ini);
            }
            else if (ini.is_value("break_formation_on_evade_dodge_time"))
            {
                block.break_formation_on_evade_dodge_time = ini.get_value_float(0);
            }
            else if (ini.is_value("regroup_formation_on_evade_dodge"))
            {
                block.regroup_formation_on_evade_dodge = ReadBool(ini);
            }
            else if (ini.is_value("break_apart_formation_on_evade_break"))
            {
                block.break_apart_formation_on_evade_break = ReadBool(ini);
            }
            else if (ini.is_value("break_formation_on_evade_break_time"))
            {
                block.break_formation_on_evade_break_time = ini.get_value_float(0);
            }
            else if (ini.is_value("regroup_formation_on_evade_break"))
            {
                block.regroup_formation_on_evade_break = ReadBool(ini);
            }
            else if (ini.is_value("formation_exit_mode"))
            {
                FindName(FORMATION_EXIT_MODES, ini.get_value_string(), ref block.formation_exit_mode);
            }
            else if (ini.is_value("formation_exit_top_turn_break_away_throttle"))
            {
                block.formation_exit_top_turn_break_away_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("formation_exit_roll_outrun_throttle"))
            {
                block.formation_exit_roll_outrun_throttle = ini.get_value_float(0);
            }
            else if (ini.is_value("formation_exit_max_time"))
            {
                block.formation_exit_max_time = ini.get_value_float(0);
            }
            else if (ini.is_value("leader_makes_me_tougher"))
            {
                block.leader_makes_me_tougher = ReadBool(ini);
            }
        }
    }

    public static void ReadJobBlock(INI_Reader ini, Pub.AI.Personality.JobStruct block, ref ID_String nickname)
    {
        int preferences = 0;

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("loot_preference"))
            {
                block.loot_preference = ReadLootPreference(ini.get_value_string());
            }
            else if (ini.is_value("loot_flee_threshold"))
            {
                block.loot_flee_threshold = ReadToughness(ini);
            }
            else if (ini.is_value("flee_scene_threat_style"))
            {
                block.flee_scene_threat_style = ReadToughness(ini);
            }
            else if (ini.is_value("flee_when_hull_damaged_percent"))
            {
                block.flee_when_hull_damaged_percent = ini.get_value_float(0);
            }
            else if (ini.is_value("flee_when_leader_flees_style"))
            {
                block.flee_when_leader_flees_style = ReadBool(ini);
            }
            else if (ini.is_value("flee_no_weapons_style"))
            {
                block.flee_no_weapons_style = ReadBool(ini);
            }
            else if (ini.is_value("scene_toughness_threshold"))
            {
                block.scene_toughness_threshold = ReadToughness(ini);
            }
            else if (ini.is_value("target_toughness_preference"))
            {
            }
            else if (ini.is_value("wait_for_leader_target"))
            {
                block.wait_for_leader_target = ReadBool(ini);
            }
            else if (ini.is_value("maximum_leader_target_distance"))
            {
                block.maximum_leader_target_distance = ini.get_value_float(0);
            }
            else if (ini.is_value("combat_drift_distance"))
            {
            }
            else if (ini.is_value("attack_order"))
            {
                ReadAttackOrder(block, ini.get_value_string()!);
            }
            else if (ini.is_value("attack_preference"))
            {
                ReadAttackPreference(block, ini, preferences);
                preferences++;
            }
            else if (ini.is_value("attack_subtarget_order"))
            {
                ReadAttackSubtargetOrder(block, ini.get_value_string()!);
            }
            else if (ini.is_value("field_targeting"))
            {
                int targeting = 1;
                FindName(FIELD_TARGETINGS, ini.get_value_string(), ref targeting);
                block.field_targeting = targeting;
            }
            else if (ini.is_value("force_attack_formation"))
            {
                block.force_attack_formation = ReadBool(ini);
                block.force_attack_formation_used = true;
            }
            else if (ini.is_value("allow_player_targeting"))
            {
                block.allow_player_targeting = ReadBool(ini);
            }
        }
    }
}

internal static partial class Blocks_cpp
{
    internal static readonly ImmutableArray<NamedValue> DIRECTIONS =
    [
        new NamedValue { name = "LEFT", value = 0 },
        new NamedValue { name = "RIGHT", value = 1 },
        new NamedValue { name = "UP", value = 2 },
        new NamedValue { name = "DOWN", value = 3 },
    ];
    internal static readonly ImmutableArray<NamedValue> EVADE_DODGE_STYLES =
    [
        new NamedValue { name = "WAGGLE", value = 0 },
        new NamedValue { name = "WAGGLE_RANDOM", value = 1 },
        new NamedValue { name = "SLIDE", value = 2 },
        new NamedValue { name = "CORKSCREW", value = 3 },
    ];
    internal static readonly ImmutableArray<NamedValue> EVADE_BREAK_STYLES =
    [
        new NamedValue { name = "SIDEWAYS", value = 0 },
        new NamedValue { name = "OUTRUN", value = 1 },
        new NamedValue { name = "REVERSE", value = 2 },
    ];
    internal static readonly ImmutableArray<NamedValue> BUZZ_HEAD_TOWARD_STYLES =
    [
        new NamedValue { name = "STRAIGHT_TO", value = 0 },
        new NamedValue { name = "SLIDE", value = 1 },
        new NamedValue { name = "WAGGLE", value = 2 },
    ];
    internal static readonly ImmutableArray<NamedValue> BUZZ_PASS_BY_STYLES =
    [
        new NamedValue { name = "STRAIGHT_BY", value = 0 },
        new NamedValue { name = "BREAK_AWAY", value = 1 },
        new NamedValue { name = "ENGINE_KILL", value = 2 },
    ];
    internal static readonly ImmutableArray<NamedValue> FORMATION_EXIT_MODES =
    [
        new NamedValue { name = "BREAK_AWAY_FROM_CENTER", value = 0 },
        new NamedValue { name = "BREAK_AWAY_FROM_CENTER_AFTERBURNER", value = 1 },
        new NamedValue { name = "BRAKE_REVERSE", value = 2 },
        new NamedValue { name = "OUTRUN", value = 3 },
        new NamedValue { name = "NOTHING", value = 5 },
    ];
    internal static readonly ImmutableArray<NamedValue> FIRE_STYLES =
    [
        new NamedValue { name = "MULTIPLE", value = 0 },
        new NamedValue { name = "SINGLE", value = 1 },
    ];
    internal static readonly ImmutableArray<NamedValue> TOUGHNESSES =
    [
        new NamedValue { name = "EASIEST", value = (int)Pub.AI.Personality.TOUGHNESS_TYPE.EASIEST },
        new NamedValue { name = "EASY", value = (int)Pub.AI.Personality.TOUGHNESS_TYPE.EASY },
        new NamedValue { name = "EQUAL", value = (int)Pub.AI.Personality.TOUGHNESS_TYPE.EQUAL },
        new NamedValue { name = "HARD", value = (int)Pub.AI.Personality.TOUGHNESS_TYPE.HARD },
        new NamedValue { name = "HARDEST", value = (int)Pub.AI.Personality.TOUGHNESS_TYPE.HARDEST },
    ];
    internal static readonly ImmutableArray<NamedValue> FIELD_TARGETINGS =
    [
        new NamedValue { name = "NEVER", value = 0 },
        new NamedValue { name = "LOW_DENSITY", value = 1 },
        new NamedValue { name = "HIGH_DENSITY", value = 2 },
        new NamedValue { name = "ALWAYS", value = 3 },
    ];
    internal static readonly ImmutableArray<NamedValue> ATTACK_TARGETS =
    [
        new NamedValue { name = "FIGHTER", value = 0 },
        new NamedValue { name = "FREIGHTER", value = 1 },
        new NamedValue { name = "TRANSPORT", value = 2 },
        new NamedValue { name = "GUNBOAT", value = 3 },
        new NamedValue { name = "CRUISER", value = 4 },
        new NamedValue { name = "CAPITAL", value = 5 },
        new NamedValue { name = "TRADELANE", value = 6 },
        new NamedValue { name = "JUMPGATE", value = 7 },
        new NamedValue { name = "WEAPONS_PLATFORM", value = 8 },
        new NamedValue { name = "DESTROYABLE_DEPOT", value = 9 },
        new NamedValue { name = "SOLAR", value = 10 },
        new NamedValue { name = "ANYTHING", value = 11 },
    ];
    internal const int ATTACK_TARGET_END = 12;
    internal static readonly ImmutableArray<NamedValue> SUBTARGETS =
    [
        new NamedValue { name = "ANYTHING", value = 6 },
        new NamedValue { name = "GUNS", value = 0 },
        new NamedValue { name = "TURRETS", value = 1 },
        new NamedValue { name = "LAUNCHERS", value = 2 },
        new NamedValue { name = "TOWERS", value = 3 },
        new NamedValue { name = "ENGINES", value = 4 },
        new NamedValue { name = "HULL", value = 5 },
    ];
    internal const int SUBTARGET_END = 7;

    internal static bool FindName(ImmutableArray<NamedValue> table, string? name, ref int value)
    {
        return FindNamedValue(table, (uint)table.Length, name, ref value);
    }

    internal static bool StringToBool(string? value)
    {
        return !string.Equals(value, "FALSE", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool ReadBool(INI_Reader ini)
    {
        return StringToBool(ini.get_value_string());
    }

    internal static float ReadAngle(INI_Reader ini)
    {
        return ini.get_value_float(0) * MathConstants.DegreesToRadians;
    }

    internal static void ReadWeight(INI_Reader ini, ImmutableArray<NamedValue> names, float[] weights)
    {
        string? name = ini.get_value_string(0);
        float weight = ini.get_value_float(1);
        int index = 0;
        if (FindName(names, name, ref index))
        {
            weights[index] = weight;
        }
    }

    internal static Pub.AI.Personality.TOUGHNESS_TYPE ReadToughness(INI_Reader ini)
    {
        int toughness = (int)Pub.AI.Personality.TOUGHNESS_TYPE.EQUAL;
        FindName(TOUGHNESSES, ini.get_value_string(), ref toughness);
        return (Pub.AI.Personality.TOUGHNESS_TYPE)toughness;
    }

    internal static string[] SplitList(string value) =>
        value.Split([' ', ',', '\t', '\n'], StringSplitOptions.RemoveEmptyEntries);

    internal static void ReadAttackOrder(Pub.AI.Personality.JobStruct block, string value)
    {
        uint last = (uint)(block.attack_order.Length - 1);
        uint count = 0;
        foreach (string token in SplitList(value))
        {
            if (count >= last)
            {
                break;
            }
            int type = 0;
            if (FindName(ATTACK_TARGETS, token, ref type))
            {
                block.attack_order[count].type = type;
                block.attack_order[count].distance = 5000.0f;
                block.attack_order[count].weapons = AttackWeapons.ALL;
                count++;
            }
        }
        block.attack_order[count].type = ATTACK_TARGET_END;
    }

    internal static void ReadAttackPreference(Pub.AI.Personality.JobStruct block, INI_Reader ini, int index)
    {
        if (index >= block.attack_order.Length - 1)
        {
            return;
        }

        int type = 0;
        if (FindName(ATTACK_TARGETS, ini.get_value_string(0), ref type))
        {
            ref Pub.AI.Personality.JobStruct.AttackOrder order = ref block.attack_order[index];
            order.type = type;
            order.distance = ini.get_value_float(1);
            order.weapons = AttackWeapons.NONE;

            string weapons = ini.get_value_string(2)!;
            if (weapons.Contains("GUNS", StringComparison.OrdinalIgnoreCase))
            {
                order.weapons |= AttackWeapons.GUNS;
            }
            if (weapons.Contains("GUIDED", StringComparison.OrdinalIgnoreCase))
            {
                order.weapons |= AttackWeapons.GUIDED;
            }
            if (weapons.Contains("UNGUIDED", StringComparison.OrdinalIgnoreCase))
            {
                order.weapons |= AttackWeapons.UNGUIDED;
            }
            if (weapons.Contains("TORPEDO", StringComparison.OrdinalIgnoreCase))
            {
                order.weapons |= AttackWeapons.TORPEDO;
            }
        }
        block.attack_order[index + 1].type = ATTACK_TARGET_END;
    }

    internal static void ReadAttackSubtargetOrder(Pub.AI.Personality.JobStruct block, string value)
    {
        uint last = (uint)(block.attack_subtarget_order.Length - 1);
        uint count = 0;
        foreach (string token in SplitList(value))
        {
            if (count >= last)
            {
                break;
            }
            int part = 0;
            if (FindName(SUBTARGETS, token, ref part))
            {
                block.attack_subtarget_order[count++] = part;
            }
        }
        block.attack_subtarget_order[count] = SUBTARGET_END;
    }

    internal static LootPreference ReadLootPreference(string? value)
    {
        if (value!.IndexOf("LT_ALL", global::System.StringComparison.Ordinal) >= 0)
        {
            return LootPreference.LT_ALL;
        }
        if (value.IndexOf("LT_NONE", global::System.StringComparison.Ordinal) >= 0)
        {
            return LootPreference.LT_NONE;
        }

        LootPreference loot = LootPreference.LT_NONE;
        if (value.IndexOf("LT_COMMODITIES", global::System.StringComparison.Ordinal) >= 0)
        {
            loot = LootPreference.LT_COMMODITIES;
        }
        if (value.IndexOf("LT_EQUIPMENT", global::System.StringComparison.Ordinal) >= 0)
        {
            loot |= LootPreference.LT_EQUIPMENT;
        }
        if (value.IndexOf("LT_POTIONS", global::System.StringComparison.Ordinal) >= 0)
        {
            loot |= LootPreference.LT_POTIONS;
        }
        return loot;
    }
}
