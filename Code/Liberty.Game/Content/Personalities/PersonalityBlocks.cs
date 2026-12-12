using System;
using System.Collections.Immutable;

namespace Liberty.Game.Content.Personalities;

public static class PersonalityBlocks
{
    public static void ReadEvadeDodgeBlock(IniFileReader ini, ShipAi.Personality.EvadeDodgeUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("evade_activate_range"))
            {
                block.EvadeActivateRange = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_cone_angle"))
            {
                block.EvadeDodgeConeAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("evade_dodge_cone_angle_variance_percent"))
            {
                block.EvadeDodgeConeAngleVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_waggle_axis_cone_angle"))
            {
                block.EvadeDodgeWaggleAxisConeAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("evade_dodge_roll_angle"))
            {
                block.EvadeDodgeRollAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("evade_dodge_interval_time"))
            {
                block.EvadeDodgeIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_interval_time_variance_percent"))
            {
                block.EvadeDodgeIntervalTimeVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_distance"))
            {
                block.EvadeDodgeDistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_time"))
            {
                block.EvadeDodgeTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_slide_throttle"))
            {
                block.EvadeDodgeSlideThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_turn_throttle"))
            {
                block.EvadeDodgeTurnThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_corkscrew_roll_throttle"))
            {
                block.EvadeDodgeCorkscrewRollThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_corkscrew_roll_flip_direction"))
            {
                block.EvadeDodgeCorkscrewRollFlipDirection = ReadBool(ini);
            }
            else if (ini.IsValue("evade_dodge_corkscrew_turn_throttle"))
            {
                block.EvadeDodgeCorkscrewTurnThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_direction_weight"))
            {
                ReadWeight(ini, s_directions, block.EvadeDodgeDirectionWeight);
            }
            else if (ini.IsValue("evade_dodge_style_weight"))
            {
                ReadWeight(ini, s_evadeDodgeStyles, block.EvadeDodgeStyleWeight);
            }
        }
    }

    public static void ReadEvadeBreakBlock(IniFileReader ini, ShipAi.Personality.EvadeBreakUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("evade_break_time"))
            {
                block.EvadeBreakTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_break_interval_time"))
            {
                block.EvadeBreakIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_break_afterburner_delay"))
            {
                block.EvadeBreakAfterburnerDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_break_afterburner_delay_variance_percent"))
            {
                block.EvadeBreakAfterburnerDelayVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_break_direction_weight"))
            {
                ReadWeight(ini, s_directions, block.EvadeBreakDirectionWeight);
            }
            else if (ini.IsValue("evade_break_roll_throttle"))
            {
                block.EvadeBreakRollThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_break_turn_throttle"))
            {
                block.EvadeBreakTurnThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_break_style_weight"))
            {
                ReadWeight(ini, s_evadeBreakStyles, block.EvadeBreakStyleWeight);
            }
            else if (ini.IsValue("evade_break_attempt_reverse_time"))
            {
                block.EvadeBreakAttemptReverseTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_break_reverse_distance"))
            {
                block.EvadeBreakReverseDistance = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadBuzzHeadTowardBlock(IniFileReader ini, ShipAi.Personality.BuzzHeadTowardUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("buzz_head_toward_style_weight"))
            {
                ReadWeight(ini, s_buzzHeadTowardStyles, block.BuzzHeadTowardStyleWeight);
            }
            else if (ini.IsValue("buzz_min_distance_to_head_toward"))
            {
                block.BuzzMinDistanceToHeadToward = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_min_distance_to_head_toward_variance_percent"))
            {
                block.BuzzMinDistanceToHeadTowardVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_max_time_to_head_away"))
            {
                block.BuzzMaxTimeToHeadAway = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_head_toward_engine_throttle"))
            {
                block.BuzzHeadTowardEngineThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_head_toward_turn_throttle"))
            {
                block.BuzzHeadTowardTurnThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_head_toward_roll_throttle"))
            {
                block.BuzzHeadTowardRollThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_head_toward_roll_flip_direction"))
            {
                block.BuzzHeadTowardRollFlipDirection = ReadBool(ini);
            }
            else if (ini.IsValue("buzz_slide_throttle"))
            {
                block.BuzzSlideThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_slide_interval_time"))
            {
                block.BuzzSlideIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_slide_interval_time_variance_percent"))
            {
                block.BuzzSlideIntervalTimeVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_dodge_direction_weight"))
            {
                ReadWeight(ini, s_directions, block.BuzzDodgeDirectionWeight);
            }
            else if (ini.IsValue("buzz_dodge_turn_throttle"))
            {
                block.BuzzDodgeTurnThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_dodge_cone_angle"))
            {
                block.BuzzDodgeConeAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("buzz_dodge_cone_angle_variance_percent"))
            {
                block.BuzzDodgeConeAngleVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_dodge_waggle_axis_cone_angle"))
            {
                block.BuzzDodgeWaggleAxisConeAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("buzz_dodge_roll_angle"))
            {
                block.BuzzDodgeRollAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("buzz_dodge_interval_time"))
            {
                block.BuzzDodgeIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_dodge_interval_time_variance_percent"))
            {
                block.BuzzDodgeIntervalTimeVariancePercent = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadBuzzPassByBlock(IniFileReader ini, ShipAi.Personality.BuzzPassByUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("buzz_pass_by_style_weight"))
            {
                ReadWeight(ini, s_buzzPassByStyles, block.BuzzPassByStyleWeight);
            }
            else if (ini.IsValue("buzz_distance_to_pass_by"))
            {
                block.BuzzDistanceToPassBy = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_pass_by_time"))
            {
                block.BuzzPassByTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_break_direction_weight"))
            {
                ReadWeight(ini, s_directions, block.BuzzBreakDirectionWeight);
            }
            else if (ini.IsValue("buzz_break_direction_cone_angle"))
            {
            }
            else if (ini.IsValue("buzz_break_turn_throttle"))
            {
                block.BuzzBreakTurnThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_pass_by_roll_throttle"))
            {
                block.BuzzPassByRollThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("buzz_drop_bomb_on_pass_by"))
            {
                block.BuzzDropBombOnPassBy = ReadBool(ini);
            }
        }
    }

    public static void ReadTrailBlock(IniFileReader ini, ShipAi.Personality.TrailUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("trail_lock_cone_angle"))
            {
                block.TrailLockConeAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("trail_break_time"))
            {
                block.TrailBreakTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("trail_min_no_lock_time"))
            {
                block.TrailMinNoLockTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("trail_break_roll_throttle"))
            {
                block.TrailBreakRollThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("trail_break_afterburner"))
            {
                block.TrailBreakAfterburner = ReadBool(ini);
            }
            else if (ini.IsValue("trail_max_turn_throttle"))
            {
                block.TrailMaxTurnThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("trail_distance"))
            {
                block.TrailDistance = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadStrafeBlock(IniFileReader ini, ShipAi.Personality.StrafeUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("strafe_run_away_distance"))
            {
                block.StrafeRunAwayDistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("strafe_attack_throttle"))
            {
                block.StrafeAttackThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("strafe_turn_throttle"))
            {
                block.StrafeTurnThrottle = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadEngineKillBlock(IniFileReader ini, ShipAi.Personality.EngineKillUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("engine_kill_search_time"))
            {
                block.EngineKillSearchTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("engine_kill_face_time"))
            {
                block.EngineKillFaceTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("engine_kill_use_afterburner"))
            {
                block.EngineKillUseAfterburner = ReadBool(ini) ? 1.0f : 0.0f;
            }
            else if (ini.IsValue("engine_kill_afterburner_time"))
            {
                block.EngineKillAfterburnerTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("engine_kill_max_target_distance"))
            {
                block.EngineKillMaxTargetDistance = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadRepairBlock(IniFileReader ini, ShipAi.Personality.RepairUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("use_shield_repair_pre_delay"))
            {
                block.UseShieldRepairPreDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("use_shield_repair_post_delay"))
            {
                block.UseShieldRepairPostDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("use_shield_repair_at_damage_percent"))
            {
                block.UseShieldRepairAtDamagePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("use_hull_repair_pre_delay"))
            {
                block.UseHullRepairPreDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("use_hull_repair_post_delay"))
            {
                block.UseHullRepairPostDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("use_hull_repair_at_damage_percent"))
            {
                block.UseHullRepairAtDamagePercent = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadGunBlock(IniFileReader ini, ShipAi.Personality.GunUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("gun_fire_interval_time"))
            {
                block.GunFireIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_fire_interval_variance_percent"))
            {
                block.GunFireIntervalVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_fire_burst_interval_time"))
            {
                block.GunFireBurstIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_fire_burst_interval_variance_percent"))
            {
                block.GunFireBurstIntervalVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("auto_turret_burst_interval_variance_percent"))
            {
                block.AutoTurretBurstIntervalVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_fire_no_burst_interval_time"))
            {
                block.GunFireNoBurstIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_fire_accuracy_cone_angle"))
            {
                block.GunFireAccuracyConeAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("gun_fire_accuracy_power"))
            {
                block.GunFireAccuracyPower = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_fire_accuracy_power_npc"))
            {
                block.GunFireAccuracyPowerNpc = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_target_point_switch_time"))
            {
                block.GunTargetPointSwitchTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_range_threshold"))
            {
                block.GunRangeThreshold = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gun_range_threshold_variance_percent"))
            {
                block.GunRangeThresholdVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("auto_turret_interval_time"))
            {
                block.AutoTurretIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("auto_turret_burst_interval_time"))
            {
                block.AutoTurretBurstIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("auto_turret_no_burst_interval_time"))
            {
                block.AutoTurretNoBurstIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("fire_style"))
            {
                int style = 1;
                FindName(s_fireStyles, ini.GetValueString(), ref style);
                block.FireStyle = style;
            }
        }
    }

    public static void ReadMineBlock(IniFileReader ini, ShipAi.Personality.MineUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("mine_launch_interval"))
            {
            }
            else if (ini.IsValue("mine_launch_cone_angle"))
            {
                block.MineLaunchConeAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("mine_launch_range"))
            {
                block.MineLaunchRange = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadMissileBlock(IniFileReader ini, ShipAi.Personality.MissileUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("missile_launch_range"))
            {
                block.MissileLaunchRange = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("missile_launch_allow_out_of_range"))
            {
            }
            else if (ini.IsValue("missile_launch_interval_time"))
            {
                block.MissileLaunchIntervalTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("missile_launch_interval_variance_percent"))
            {
                block.MissileLaunchIntervalVariancePercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("missile_launch_cone_angle"))
            {
                block.MissileLaunchConeAngle = ReadAngle(ini);
            }
            else if (ini.IsValue("anti_cruise_missile_min_distance"))
            {
                block.AntiCruiseMissileMinDistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("anti_cruise_missile_max_distance"))
            {
                block.AntiCruiseMissileMaxDistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("anti_cruise_missile_pre_fire_delay"))
            {
                block.AntiCruiseMissilePreFireDelay = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("anti_cruise_missile_interval_time"))
            {
                block.AntiCruiseMissileIntervalTime = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadDamageReactionBlock(IniFileReader ini, ShipAi.Personality.DamageReactionSettings block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("evade_break_damage_trigger_percent"))
            {
                block.EvadeBreakDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_dodge_more_damage_trigger_percent"))
            {
                block.EvadeDodgeMoreDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("drop_mines_damage_trigger_percent"))
            {
                block.DropMinesDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("drop_mines_damage_trigger_time"))
            {
                block.DropMinesDamageTriggerTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("engine_kill_face_damage_trigger_percent"))
            {
                block.EngineKillFaceDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("engine_kill_face_damage_trigger_time"))
            {
                block.EngineKillFaceDamageTriggerTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("roll_damage_trigger_percent"))
            {
                block.RollDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("roll_damage_trigger_time"))
            {
                block.RollDamageTriggerTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("afterburner_damage_trigger_percent"))
            {
                block.AfterburnerDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("afterburner_damage_trigger_time"))
            {
                block.AfterburnerDamageTriggerTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("brake_reverse_damage_trigger_percent"))
            {
                block.BrakeReverseDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("fire_guns_damage_trigger_percent"))
            {
                block.FireGunsDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("fire_guns_damage_trigger_time"))
            {
                block.FireGunsDamageTriggerTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("fire_missiles_damage_trigger_percent"))
            {
                block.FireMissilesDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("fire_missiles_damage_trigger_time"))
            {
                block.FireMissilesDamageTriggerTime = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadMissileReactionBlock(IniFileReader ini, ShipAi.Personality.MissileReactionSettings block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("evade_missile_distance"))
            {
                block.EvadeMissileDistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_break_missile_reaction_time"))
            {
                block.EvadeBreakMissileReactionTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_slide_missile_reaction_time"))
            {
                block.EvadeSlideMissileReactionTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("evade_afterburn_missile_reaction_time"))
            {
                block.EvadeAfterburnMissileReactionTime = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadCountermeasureBlock(IniFileReader ini, ShipAi.Personality.CountermeasureUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("countermeasure_active_time"))
            {
                block.CountermeasureActiveTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("countermeasure_unactive_time"))
            {
                block.CountermeasureUnactiveTime = ini.GetValueFloat(0);
            }
        }
    }

    public static void ReadFormationBlock(IniFileReader ini, ShipAi.Personality.FormationUse block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("force_attack_formation_active_time"))
            {
                block.ForceAttackFormationActiveTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("force_attack_formation_unactive_time"))
            {
                block.ForceAttackFormationUnactiveTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("break_formation_damage_trigger_percent"))
            {
                block.BreakFormationDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("break_formation_damage_trigger_time"))
            {
                block.BreakFormationDamageTriggerTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("break_apart_formation_damage_trigger_percent"))
            {
                block.BreakApartFormationDamageTriggerPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("break_apart_formation_damage_trigger_time"))
            {
                block.BreakApartFormationDamageTriggerTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("break_formation_missile_reaction_time"))
            {
                block.BreakFormationMissileReactionTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("break_apart_formation_missile_reaction_time"))
            {
                block.BreakApartFormationMissileReactionTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("break_apart_formation_on_buzz_head_toward"))
            {
                block.BreakApartFormationOnBuzzHeadToward = ReadBool(ini);
            }
            else if (ini.IsValue("break_formation_on_buzz_head_toward_time"))
            {
                block.BreakFormationOnBuzzHeadTowardTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("regroup_formation_on_buzz_head_toward"))
            {
                block.RegroupFormationOnBuzzHeadToward = ReadBool(ini);
            }
            else if (ini.IsValue("break_apart_formation_on_buzz_pass_by"))
            {
                block.BreakApartFormationOnBuzzPassBy = ReadBool(ini);
            }
            else if (ini.IsValue("break_formation_on_buzz_pass_by_time"))
            {
                block.BreakFormationOnBuzzPassByTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("regroup_formation_on_buzz_pass_by"))
            {
                block.RegroupFormationOnBuzzPassBy = ReadBool(ini);
            }
            else if (ini.IsValue("break_apart_formation_on_evade_dodge"))
            {
                block.BreakApartFormationOnEvadeDodge = ReadBool(ini);
            }
            else if (ini.IsValue("break_formation_on_evade_dodge_time"))
            {
                block.BreakFormationOnEvadeDodgeTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("regroup_formation_on_evade_dodge"))
            {
                block.RegroupFormationOnEvadeDodge = ReadBool(ini);
            }
            else if (ini.IsValue("break_apart_formation_on_evade_break"))
            {
                block.BreakApartFormationOnEvadeBreak = ReadBool(ini);
            }
            else if (ini.IsValue("break_formation_on_evade_break_time"))
            {
                block.BreakFormationOnEvadeBreakTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("regroup_formation_on_evade_break"))
            {
                block.RegroupFormationOnEvadeBreak = ReadBool(ini);
            }
            else if (ini.IsValue("formation_exit_mode"))
            {
                FindName(s_formationExitModes, ini.GetValueString(), ref block.FormationExitMode);
            }
            else if (ini.IsValue("formation_exit_top_turn_break_away_throttle"))
            {
                block.FormationExitTopTurnBreakAwayThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("formation_exit_roll_outrun_throttle"))
            {
                block.FormationExitRollOutrunThrottle = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("formation_exit_max_time"))
            {
                block.FormationExitMaxTime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("leader_makes_me_tougher"))
            {
                block.LeaderMakesMeTougher = ReadBool(ini);
            }
        }
    }

    public static void ReadJobBlock(IniFileReader ini, ShipAi.Personality.JobSettings block, ref IdString nickname)
    {
        int attackPreferenceCount = 0;

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("loot_preference"))
            {
                block.LootPreference = ReadLootPreference(ini.GetValueString());
            }
            else if (ini.IsValue("loot_flee_threshold"))
            {
                block.LootFleeThreshold = ReadToughness(ini);
            }
            else if (ini.IsValue("flee_scene_threat_style"))
            {
                block.FleeSceneThreatStyle = ReadToughness(ini);
            }
            else if (ini.IsValue("flee_when_hull_damaged_percent"))
            {
                block.FleeWhenHullDamagedPercent = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("flee_when_leader_flees_style"))
            {
                block.FleeWhenLeaderFleesStyle = ReadBool(ini);
            }
            else if (ini.IsValue("flee_no_weapons_style"))
            {
                block.FleeNoWeaponsStyle = ReadBool(ini);
            }
            else if (ini.IsValue("scene_toughness_threshold"))
            {
                block.SceneToughnessThreshold = ReadToughness(ini);
            }
            else if (ini.IsValue("target_toughness_preference"))
            {
            }
            else if (ini.IsValue("wait_for_leader_target"))
            {
                block.WaitForLeaderTarget = ReadBool(ini);
            }
            else if (ini.IsValue("maximum_leader_target_distance"))
            {
                block.MaximumLeaderTargetDistance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("combat_drift_distance"))
            {
            }
            else if (ini.IsValue("attack_order"))
            {
                ReadAttackOrder(block, ini.GetValueString()!);
            }
            else if (ini.IsValue("attack_preference"))
            {
                ReadAttackPreference(block, ini, attackPreferenceCount);
                attackPreferenceCount++;
            }
            else if (ini.IsValue("attack_subtarget_order"))
            {
                ReadAttackSubtargetOrder(block, ini.GetValueString()!);
            }
            else if (ini.IsValue("field_targeting"))
            {
                int targeting = 1;
                FindName(s_fieldTargetings, ini.GetValueString(), ref targeting);
                block.FieldTargeting = targeting;
            }
            else if (ini.IsValue("force_attack_formation"))
            {
                block.ForceAttackFormation = ReadBool(ini);
                block.ForceAttackFormationUsed = true;
            }
            else if (ini.IsValue("allow_player_targeting"))
            {
                block.AllowPlayerTargeting = ReadBool(ini);
            }
        }
    }

    internal static readonly ImmutableArray<NamedValue> s_directions =
    [
        new NamedValue { Name = "LEFT", Value = 0 },
        new NamedValue { Name = "RIGHT", Value = 1 },
        new NamedValue { Name = "UP", Value = 2 },
        new NamedValue { Name = "DOWN", Value = 3 },
    ];
    internal static readonly ImmutableArray<NamedValue> s_evadeDodgeStyles =
    [
        new NamedValue { Name = "WAGGLE", Value = 0 },
        new NamedValue { Name = "WAGGLE_RANDOM", Value = 1 },
        new NamedValue { Name = "SLIDE", Value = 2 },
        new NamedValue { Name = "CORKSCREW", Value = 3 },
    ];
    internal static readonly ImmutableArray<NamedValue> s_evadeBreakStyles =
    [
        new NamedValue { Name = "SIDEWAYS", Value = 0 },
        new NamedValue { Name = "OUTRUN", Value = 1 },
        new NamedValue { Name = "REVERSE", Value = 2 },
    ];
    internal static readonly ImmutableArray<NamedValue> s_buzzHeadTowardStyles =
    [
        new NamedValue { Name = "STRAIGHT_TO", Value = 0 },
        new NamedValue { Name = "SLIDE", Value = 1 },
        new NamedValue { Name = "WAGGLE", Value = 2 },
    ];
    internal static readonly ImmutableArray<NamedValue> s_buzzPassByStyles =
    [
        new NamedValue { Name = "STRAIGHT_BY", Value = 0 },
        new NamedValue { Name = "BREAK_AWAY", Value = 1 },
        new NamedValue { Name = "ENGINE_KILL", Value = 2 },
    ];
    internal static readonly ImmutableArray<NamedValue> s_formationExitModes =
    [
        new NamedValue { Name = "BREAK_AWAY_FROM_CENTER", Value = 0 },
        new NamedValue { Name = "BREAK_AWAY_FROM_CENTER_AFTERBURNER", Value = 1 },
        new NamedValue { Name = "BRAKE_REVERSE", Value = 2 },
        new NamedValue { Name = "OUTRUN", Value = 3 },
        new NamedValue { Name = "NOTHING", Value = 5 },
    ];
    internal static readonly ImmutableArray<NamedValue> s_fireStyles =
    [
        new NamedValue { Name = "MULTIPLE", Value = 0 },
        new NamedValue { Name = "SINGLE", Value = 1 },
    ];
    internal static readonly ImmutableArray<NamedValue> s_toughnesses =
    [
        new NamedValue { Name = "EASIEST", Value = (int)ShipAi.Personality.ToughnessType.Easiest },
        new NamedValue { Name = "EASY", Value = (int)ShipAi.Personality.ToughnessType.Easy },
        new NamedValue { Name = "EQUAL", Value = (int)ShipAi.Personality.ToughnessType.Equal },
        new NamedValue { Name = "HARD", Value = (int)ShipAi.Personality.ToughnessType.Hard },
        new NamedValue { Name = "HARDEST", Value = (int)ShipAi.Personality.ToughnessType.Hardest },
    ];
    internal static readonly ImmutableArray<NamedValue> s_fieldTargetings =
    [
        new NamedValue { Name = "NEVER", Value = 0 },
        new NamedValue { Name = "LOW_DENSITY", Value = 1 },
        new NamedValue { Name = "HIGH_DENSITY", Value = 2 },
        new NamedValue { Name = "ALWAYS", Value = 3 },
    ];
    internal static readonly ImmutableArray<NamedValue> s_attackTargets =
    [
        new NamedValue { Name = "FIGHTER", Value = 0 },
        new NamedValue { Name = "FREIGHTER", Value = 1 },
        new NamedValue { Name = "TRANSPORT", Value = 2 },
        new NamedValue { Name = "GUNBOAT", Value = 3 },
        new NamedValue { Name = "CRUISER", Value = 4 },
        new NamedValue { Name = "CAPITAL", Value = 5 },
        new NamedValue { Name = "TRADELANE", Value = 6 },
        new NamedValue { Name = "JUMPGATE", Value = 7 },
        new NamedValue { Name = "WEAPONS_PLATFORM", Value = 8 },
        new NamedValue { Name = "DESTROYABLE_DEPOT", Value = 9 },
        new NamedValue { Name = "SOLAR", Value = 10 },
        new NamedValue { Name = "ANYTHING", Value = 11 },
    ];
    internal const int AttackTargetEnd = 12;

    internal static readonly ImmutableArray<NamedValue> s_subTargets =
    [
        new NamedValue { Name = "ANYTHING", Value = 6 },
        new NamedValue { Name = "GUNS", Value = 0 },
        new NamedValue { Name = "TURRETS", Value = 1 },
        new NamedValue { Name = "LAUNCHERS", Value = 2 },
        new NamedValue { Name = "TOWERS", Value = 3 },
        new NamedValue { Name = "ENGINES", Value = 4 },
        new NamedValue { Name = "HULL", Value = 5 },
    ];
    internal const int SubtargetEnd = 7;

    internal static bool FindName(ImmutableArray<NamedValue> table, string? name, ref int value)
    {
        return NamedValue.Find(table, (uint)table.Length, name, ref value);
    }

    internal static bool StringToBool(string? value)
    {
        return !string.Equals(value, "FALSE", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool ReadBool(IniFileReader ini)
    {
        return StringToBool(ini.GetValueString());
    }

    internal static float ReadAngle(IniFileReader ini)
    {
        return ini.GetValueFloat(0) * MathConstants.DegreesToRadians;
    }

    internal static void ReadWeight(IniFileReader ini, ImmutableArray<NamedValue> names, float[] weights)
    {
        string? name = ini.GetValueString(0);
        float weight = ini.GetValueFloat(1);
        int index = 0;
        if (FindName(names, name, ref index))
        {
            weights[index] = weight;
        }
    }

    internal static ShipAi.Personality.ToughnessType ReadToughness(IniFileReader ini)
    {
        int toughness = (int)ShipAi.Personality.ToughnessType.Equal;
        FindName(s_toughnesses, ini.GetValueString(), ref toughness);
        return (ShipAi.Personality.ToughnessType)toughness;
    }

    internal static string[] SplitList(string value) =>
        value.Split([' ', ',', '\t', '\n'], StringSplitOptions.RemoveEmptyEntries);

    internal static void ReadAttackOrder(ShipAi.Personality.JobSettings block, string value)
    {
        uint endIndex = (uint)(block.AttackOrders.Length - 1);
        uint count = 0;
        foreach (string token in SplitList(value))
        {
            if (count >= endIndex)
            {
                break;
            }
            int type = 0;
            if (FindName(s_attackTargets, token, ref type))
            {
                block.AttackOrders[count].Type = type;
                block.AttackOrders[count].Distance = 5000.0f;
                block.AttackOrders[count].Weapons = AttackWeapons.All;
                count++;
            }
        }
        block.AttackOrders[count].Type = AttackTargetEnd;
    }

    internal static void ReadAttackPreference(ShipAi.Personality.JobSettings block, IniFileReader ini, int index)
    {
        if (index >= block.AttackOrders.Length - 1)
        {
            return;
        }

        int type = 0;
        if (FindName(s_attackTargets, ini.GetValueString(0), ref type))
        {
            ref ShipAi.Personality.JobSettings.AttackOrder order = ref block.AttackOrders[index];
            order.Type = type;
            order.Distance = ini.GetValueFloat(1);
            order.Weapons = AttackWeapons.None;

            string weapons = ini.GetValueString(2)!;
            if (weapons.Contains("GUNS", StringComparison.OrdinalIgnoreCase))
            {
                order.Weapons |= AttackWeapons.Guns;
            }
            if (weapons.Contains("GUIDED", StringComparison.OrdinalIgnoreCase))
            {
                order.Weapons |= AttackWeapons.Guided;
            }
            if (weapons.Contains("UNGUIDED", StringComparison.OrdinalIgnoreCase))
            {
                order.Weapons |= AttackWeapons.Unguided;
            }
            if (weapons.Contains("TORPEDO", StringComparison.OrdinalIgnoreCase))
            {
                order.Weapons |= AttackWeapons.Torpedo;
            }
        }
        block.AttackOrders[index + 1].Type = AttackTargetEnd;
    }

    internal static void ReadAttackSubtargetOrder(ShipAi.Personality.JobSettings block, string value)
    {
        uint endIndex = (uint)(block.AttackSubtargetOrder.Length - 1);
        uint count = 0;
        foreach (string token in SplitList(value))
        {
            if (count >= endIndex)
            {
                break;
            }
            int part = 0;
            if (FindName(s_subTargets, token, ref part))
            {
                block.AttackSubtargetOrder[count++] = part;
            }
        }
        block.AttackSubtargetOrder[count] = SubtargetEnd;
    }

    internal static LootPreference ReadLootPreference(string? value)
    {
        if (value!.IndexOf("LT_ALL", global::System.StringComparison.Ordinal) >= 0)
        {
            return LootPreference.All;
        }
        if (value.IndexOf("LT_NONE", global::System.StringComparison.Ordinal) >= 0)
        {
            return LootPreference.None;
        }

        LootPreference loot = LootPreference.None;
        if (value.IndexOf("LT_COMMODITIES", global::System.StringComparison.Ordinal) >= 0)
        {
            loot = LootPreference.Commodities;
        }
        if (value.IndexOf("LT_EQUIPMENT", global::System.StringComparison.Ordinal) >= 0)
        {
            loot |= LootPreference.Equipment;
        }
        if (value.IndexOf("LT_POTIONS", global::System.StringComparison.Ordinal) >= 0)
        {
            loot |= LootPreference.Potions;
        }
        return loot;
    }
}
