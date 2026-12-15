using System;
using System.Collections.Immutable;
using Liberty.Game.Common;
using Liberty.Game.Common.Ai;
using Liberty.Game.Server;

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
                if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
                {
                    block.EvadeDodgeDirectionWeight[direction] = weight;
                }
            }
            else if (ini.IsValue("evade_dodge_style_weight"))
            {
                if (ReadWeight(ini, s_evadeDodgeStyles) is (DodgeStyle style, float weight))
                {
                    block.EvadeDodgeStyleWeight[(int)style] = weight;
                }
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
                if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
                {
                    block.EvadeBreakDirectionWeight[direction] = weight;
                }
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
                if (ReadWeight(ini, s_evadeBreakStyles) is (BreakAwayStyle style, float weight))
                {
                    block.EvadeBreakStyleWeight[(int)style] = weight;
                }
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
                if (ReadWeight(ini, s_buzzHeadTowardStyles) is (HeadTowardStyle style, float weight))
                {
                    block.BuzzHeadTowardStyleWeight[(int)style] = weight;
                }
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
                if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
                {
                    block.BuzzDodgeDirectionWeight[direction] = weight;
                }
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
                if (ReadWeight(ini, s_buzzPassByStyles) is (PassByStyle style, float weight))
                {
                    block.BuzzPassByStyleWeight[(int)style] = weight;
                }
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
                if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
                {
                    block.BuzzBreakDirectionWeight[direction] = weight;
                }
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
                block.EngineKillUseAfterburner = ReadBool(ini);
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
                FireStyle style = FireStyle.Single;
                Archetype.FindName(s_fireStyles.AsSpan(), ini.GetValueString(), ref style);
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
                Archetype.FindName(s_formationExitModes.AsSpan(), ini.GetValueString(), ref block.FormationExitMode);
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
                ReadAttackOrder(block, ini.GetValueString());
            }
            else if (ini.IsValue("attack_preference"))
            {
                ReadAttackPreference(block, ini, attackPreferenceCount);
                attackPreferenceCount++;
            }
            else if (ini.IsValue("attack_subtarget_order"))
            {
                ReadAttackSubtargetOrder(block, ini.GetValueString());
            }
            else if (ini.IsValue("field_targeting"))
            {
                FieldTargeting targeting = FieldTargeting.LowDensity;
                Archetype.FindName(s_fieldTargetings.AsSpan(), ini.GetValueString(), ref targeting);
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

    internal static readonly ImmutableArray<Archetype.NameValue<PickedDirection>> s_directions =
    [
        new() { Name = "LEFT", Value = PickedDirection.Left },
        new() { Name = "RIGHT", Value = PickedDirection.Right },
        new() { Name = "UP", Value = PickedDirection.Up },
        new() { Name = "DOWN", Value = PickedDirection.Down },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<DodgeStyle>> s_evadeDodgeStyles =
    [
        new() { Name = "WAGGLE", Value = DodgeStyle.Waggle },
        new() { Name = "WAGGLE_RANDOM", Value = DodgeStyle.RandomTurn },
        new() { Name = "SLIDE", Value = DodgeStyle.Slide },
        new() { Name = "CORKSCREW", Value = DodgeStyle.Corkscrew },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<BreakAwayStyle>> s_evadeBreakStyles =
    [
        new() { Name = "SIDEWAYS", Value = BreakAwayStyle.Sideways },
        new() { Name = "OUTRUN", Value = BreakAwayStyle.Outrun },
        new() { Name = "REVERSE", Value = BreakAwayStyle.Reverse },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<HeadTowardStyle>> s_buzzHeadTowardStyles =
    [
        new() { Name = "STRAIGHT_TO", Value = HeadTowardStyle.Straight },
        new() { Name = "SLIDE", Value = HeadTowardStyle.Slide },
        new() { Name = "WAGGLE", Value = HeadTowardStyle.Waggle },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<PassByStyle>> s_buzzPassByStyles =
    [
        new() { Name = "STRAIGHT_BY", Value = PassByStyle.FlyStraight },
        new() { Name = "BREAK_AWAY", Value = PassByStyle.BreakAway },
        new() { Name = "ENGINE_KILL", Value = PassByStyle.EngineKill },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<FormationExitMode>> s_formationExitModes =
    [
        new() { Name = "BREAK_AWAY_FROM_CENTER", Value = FormationExitMode.BreakAwayFromCenter },
        new() { Name = "BREAK_AWAY_FROM_CENTER_AFTERBURNER", Value = FormationExitMode.BreakAwayFromCenterAfterburner },
        new() { Name = "BRAKE_REVERSE", Value = FormationExitMode.BrakeReverse },
        new() { Name = "OUTRUN", Value = FormationExitMode.Outrun },
        new() { Name = "NOTHING", Value = FormationExitMode.Nothing },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<FireStyle>> s_fireStyles =
    [
        new() { Name = "MULTIPLE", Value = FireStyle.Multiple },
        new() { Name = "SINGLE", Value = FireStyle.Single },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<ShipAi.Personality.ToughnessType>> s_toughnesses =
    [
        new() { Name = "EASIEST", Value = ShipAi.Personality.ToughnessType.Easiest },
        new() { Name = "EASY", Value = ShipAi.Personality.ToughnessType.Easy },
        new() { Name = "EQUAL", Value = ShipAi.Personality.ToughnessType.Equal },
        new() { Name = "HARD", Value = ShipAi.Personality.ToughnessType.Hard },
        new() { Name = "HARDEST", Value = ShipAi.Personality.ToughnessType.Hardest },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<FieldTargeting>> s_fieldTargetings =
    [
        new() { Name = "NEVER", Value = FieldTargeting.Never },
        new() { Name = "LOW_DENSITY", Value = FieldTargeting.LowDensity },
        new() { Name = "HIGH_DENSITY", Value = FieldTargeting.HighDensity },
        new() { Name = "ALWAYS", Value = FieldTargeting.Always },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<AttackTarget>> s_attackTargets =
    [
        new() { Name = "FIGHTER", Value = AttackTarget.Fighter },
        new() { Name = "FREIGHTER", Value = AttackTarget.Freighter },
        new() { Name = "TRANSPORT", Value = AttackTarget.Transport },
        new() { Name = "GUNBOAT", Value = AttackTarget.Gunboat },
        new() { Name = "CRUISER", Value = AttackTarget.Cruiser },
        new() { Name = "CAPITAL", Value = AttackTarget.Capital },
        new() { Name = "TRADELANE", Value = AttackTarget.Tradelane },
        new() { Name = "JUMPGATE", Value = AttackTarget.JumpGate },
        new() { Name = "WEAPONS_PLATFORM", Value = AttackTarget.WeaponsPlatform },
        new() { Name = "DESTROYABLE_DEPOT", Value = AttackTarget.DestroyableDepot },
        new() { Name = "SOLAR", Value = AttackTarget.Solar },
        new() { Name = "ANYTHING", Value = AttackTarget.Anything },
    ];
    internal static readonly ImmutableArray<Archetype.NameValue<AttackSubtarget>> s_subTargets =
    [
        new() { Name = "ANYTHING", Value = AttackSubtarget.Anything },
        new() { Name = "GUNS", Value = AttackSubtarget.Guns },
        new() { Name = "TURRETS", Value = AttackSubtarget.Turrets },
        new() { Name = "LAUNCHERS", Value = AttackSubtarget.Launchers },
        new() { Name = "TOWERS", Value = AttackSubtarget.Towers },
        new() { Name = "ENGINES", Value = AttackSubtarget.Engines },
        new() { Name = "HULL", Value = AttackSubtarget.Hull },
    ];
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

    private static (T Choice, float Weight)? ReadWeight<T>(IniFileReader ini, ImmutableArray<Archetype.NameValue<T>> names)
        where T : struct, Enum
    {
        T choice = default;
        return Archetype.FindName(names.AsSpan(), ini.GetValueString(0), ref choice) ? (choice, ini.GetValueFloat(1)) : null;
    }

    internal static ShipAi.Personality.ToughnessType ReadToughness(IniFileReader ini)
    {
        ShipAi.Personality.ToughnessType toughness = ShipAi.Personality.ToughnessType.Equal;
        Archetype.FindName(s_toughnesses.AsSpan(), ini.GetValueString(), ref toughness);
        return toughness;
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
            AttackTarget type = default;
            if (Archetype.FindName(s_attackTargets.AsSpan(), token, ref type))
            {
                block.AttackOrders[count].Type = type;
                block.AttackOrders[count].Distance = 5000.0f;
                block.AttackOrders[count].Weapons = AttackWeapons.All;
                count++;
            }
        }
        block.AttackOrders[count].Type = AttackTarget.End;
    }

    internal static void ReadAttackPreference(ShipAi.Personality.JobSettings block, IniFileReader ini, int index)
    {
        if (index >= block.AttackOrders.Length - 1)
        {
            return;
        }

        AttackTarget type = default;
        if (Archetype.FindName(s_attackTargets.AsSpan(), ini.GetValueString(0), ref type))
        {
            ref ShipAi.Personality.JobSettings.AttackOrder order = ref block.AttackOrders[index];
            order.Type = type;
            order.Distance = ini.GetValueFloat(1);

            string weapons = ini.GetValueString(2);
            order.Weapons = new AttackWeapons(
                Guns: weapons.Contains("GUNS", StringComparison.OrdinalIgnoreCase),
                Guided: weapons.Contains("GUIDED", StringComparison.OrdinalIgnoreCase),
                Unguided: weapons.Contains("UNGUIDED", StringComparison.OrdinalIgnoreCase),
                Torpedo: weapons.Contains("TORPEDO", StringComparison.OrdinalIgnoreCase));
        }
        block.AttackOrders[index + 1].Type = AttackTarget.End;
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
            AttackSubtarget part = default;
            if (Archetype.FindName(s_subTargets.AsSpan(), token, ref part))
            {
                block.AttackSubtargetOrder[count++] = part;
            }
        }
        block.AttackSubtargetOrder[count] = AttackSubtarget.End;
    }

    internal static LootPreference ReadLootPreference(string value)
    {
        if (value.IndexOf("LT_ALL", global::System.StringComparison.Ordinal) >= 0)
        {
            return LootPreference.All;
        }
        if (value.IndexOf("LT_NONE", global::System.StringComparison.Ordinal) >= 0)
        {
            return LootPreference.None;
        }

        return new LootPreference(
            Commodities: value.IndexOf("LT_COMMODITIES", global::System.StringComparison.Ordinal) >= 0,
            Equipment: value.IndexOf("LT_EQUIPMENT", global::System.StringComparison.Ordinal) >= 0,
            Potions: value.IndexOf("LT_POTIONS", global::System.StringComparison.Ordinal) >= 0);
    }
}
