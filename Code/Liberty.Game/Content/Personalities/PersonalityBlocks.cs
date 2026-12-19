using System;
using System.Collections.Immutable;
using Liberty.Game.Common;
using Liberty.Game.Common.Ai;
using Liberty.Game.Server;

namespace Liberty.Game.Content.Personalities;

public static class PersonalityBlocks
{
    public static void ReadEvadeDodgeBlock(IniFileReader ini, ShipAi.Personality.EvadeDodgeUse block, ref IdString nickname) => ReadBlock(ini, s_evadeDodgeFields, block, ref nickname);

    public static void ReadEvadeBreakBlock(IniFileReader ini, ShipAi.Personality.EvadeBreakUse block, ref IdString nickname) => ReadBlock(ini, s_evadeBreakFields, block, ref nickname);

    public static void ReadBuzzHeadTowardBlock(IniFileReader ini, ShipAi.Personality.BuzzHeadTowardUse block, ref IdString nickname) => ReadBlock(ini, s_buzzHeadTowardFields, block, ref nickname);

    public static void ReadBuzzPassByBlock(IniFileReader ini, ShipAi.Personality.BuzzPassByUse block, ref IdString nickname) => ReadBlock(ini, s_buzzPassByFields, block, ref nickname);

    public static void ReadTrailBlock(IniFileReader ini, ShipAi.Personality.TrailUse block, ref IdString nickname) => ReadBlock(ini, s_trailFields, block, ref nickname);

    public static void ReadStrafeBlock(IniFileReader ini, ShipAi.Personality.StrafeUse block, ref IdString nickname) => ReadBlock(ini, s_strafeFields, block, ref nickname);

    public static void ReadEngineKillBlock(IniFileReader ini, ShipAi.Personality.EngineKillUse block, ref IdString nickname) => ReadBlock(ini, s_engineKillFields, block, ref nickname);

    public static void ReadRepairBlock(IniFileReader ini, ShipAi.Personality.RepairUse block, ref IdString nickname) => ReadBlock(ini, s_repairFields, block, ref nickname);

    public static void ReadGunBlock(IniFileReader ini, ShipAi.Personality.GunUse block, ref IdString nickname) => ReadBlock(ini, s_gunFields, block, ref nickname);

    public static void ReadMineBlock(IniFileReader ini, ShipAi.Personality.MineUse block, ref IdString nickname) => ReadBlock(ini, s_mineFields, block, ref nickname);

    public static void ReadMissileBlock(IniFileReader ini, ShipAi.Personality.MissileUse block, ref IdString nickname) => ReadBlock(ini, s_missileFields, block, ref nickname);

    public static void ReadDamageReactionBlock(IniFileReader ini, ShipAi.Personality.DamageReactionSettings block, ref IdString nickname) => ReadBlock(ini, s_damageReactionFields, block, ref nickname);

    public static void ReadMissileReactionBlock(IniFileReader ini, ShipAi.Personality.MissileReactionSettings block, ref IdString nickname) => ReadBlock(ini, s_missileReactionFields, block, ref nickname);

    public static void ReadCountermeasureBlock(IniFileReader ini, ShipAi.Personality.CountermeasureUse block, ref IdString nickname) => ReadBlock(ini, s_countermeasureFields, block, ref nickname);

    public static void ReadFormationBlock(IniFileReader ini, ShipAi.Personality.FormationUse block, ref IdString nickname) => ReadBlock(ini, s_formationFields, block, ref nickname);

    private static void ReadBlock<T>(IniFileReader ini, IniFields<T> fields, T block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else
            {
                fields.Read(ini, block);
            }
        }
    }

    private static readonly IniFields<ShipAi.Personality.EvadeDodgeUse> s_evadeDodgeFields = new()
    {
        ["evade_activate_range"] = (block, ini) => block.EvadeActivateRange = ini.GetValueFloat(0),
        ["evade_dodge_cone_angle"] = (block, ini) => block.EvadeDodgeConeAngle = ReadAngle(ini),
        ["evade_dodge_cone_angle_variance_percent"] = (block, ini) => block.EvadeDodgeConeAngleVariancePercent = ini.GetValueFloat(0),
        ["evade_dodge_waggle_axis_cone_angle"] = (block, ini) => block.EvadeDodgeWaggleAxisConeAngle = ReadAngle(ini),
        ["evade_dodge_roll_angle"] = (block, ini) => block.EvadeDodgeRollAngle = ReadAngle(ini),
        ["evade_dodge_interval_time"] = (block, ini) => block.EvadeDodgeIntervalTime = ini.GetValueFloat(0),
        ["evade_dodge_interval_time_variance_percent"] = (block, ini) => block.EvadeDodgeIntervalTimeVariancePercent = ini.GetValueFloat(0),
        ["evade_dodge_distance"] = (block, ini) => block.EvadeDodgeDistance = ini.GetValueFloat(0),
        ["evade_dodge_time"] = (block, ini) => block.EvadeDodgeTime = ini.GetValueFloat(0),
        ["evade_dodge_slide_throttle"] = (block, ini) => block.EvadeDodgeSlideThrottle = ini.GetValueFloat(0),
        ["evade_dodge_turn_throttle"] = (block, ini) => block.EvadeDodgeTurnThrottle = ini.GetValueFloat(0),
        ["evade_dodge_corkscrew_roll_throttle"] = (block, ini) => block.EvadeDodgeCorkscrewRollThrottle = ini.GetValueFloat(0),
        ["evade_dodge_corkscrew_roll_flip_direction"] = (block, ini) => block.EvadeDodgeCorkscrewRollFlipDirection = ReadBool(ini),
        ["evade_dodge_corkscrew_turn_throttle"] = (block, ini) => block.EvadeDodgeCorkscrewTurnThrottle = ini.GetValueFloat(0),
        ["evade_dodge_direction_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
            {
                block.EvadeDodgeDirectionWeight[direction] = weight;
            }
        },
        ["evade_dodge_style_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_evadeDodgeStyles) is (DodgeStyle style, float weight))
            {
                block.EvadeDodgeStyleWeight[(int)style] = weight;
            }
        },
    };

    private static readonly IniFields<ShipAi.Personality.EvadeBreakUse> s_evadeBreakFields = new()
    {
        ["evade_break_time"] = (block, ini) => block.EvadeBreakTime = ini.GetValueFloat(0),
        ["evade_break_interval_time"] = (block, ini) => block.EvadeBreakIntervalTime = ini.GetValueFloat(0),
        ["evade_break_afterburner_delay"] = (block, ini) => block.EvadeBreakAfterburnerDelay = ini.GetValueFloat(0),
        ["evade_break_afterburner_delay_variance_percent"] = (block, ini) => block.EvadeBreakAfterburnerDelayVariancePercent = ini.GetValueFloat(0),
        ["evade_break_direction_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
            {
                block.EvadeBreakDirectionWeight[direction] = weight;
            }
        },
        ["evade_break_roll_throttle"] = (block, ini) => block.EvadeBreakRollThrottle = ini.GetValueFloat(0),
        ["evade_break_turn_throttle"] = (block, ini) => block.EvadeBreakTurnThrottle = ini.GetValueFloat(0),
        ["evade_break_style_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_evadeBreakStyles) is (BreakAwayStyle style, float weight))
            {
                block.EvadeBreakStyleWeight[(int)style] = weight;
            }
        },
        ["evade_break_attempt_reverse_time"] = (block, ini) => block.EvadeBreakAttemptReverseTime = ini.GetValueFloat(0),
        ["evade_break_reverse_distance"] = (block, ini) => block.EvadeBreakReverseDistance = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.BuzzHeadTowardUse> s_buzzHeadTowardFields = new()
    {
        ["buzz_head_toward_style_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_buzzHeadTowardStyles) is (HeadTowardStyle style, float weight))
            {
                block.BuzzHeadTowardStyleWeight[(int)style] = weight;
            }
        },
        ["buzz_min_distance_to_head_toward"] = (block, ini) => block.BuzzMinDistanceToHeadToward = ini.GetValueFloat(0),
        ["buzz_min_distance_to_head_toward_variance_percent"] = (block, ini) => block.BuzzMinDistanceToHeadTowardVariancePercent = ini.GetValueFloat(0),
        ["buzz_max_time_to_head_away"] = (block, ini) => block.BuzzMaxTimeToHeadAway = ini.GetValueFloat(0),
        ["buzz_head_toward_engine_throttle"] = (block, ini) => block.BuzzHeadTowardEngineThrottle = ini.GetValueFloat(0),
        ["buzz_head_toward_turn_throttle"] = (block, ini) => block.BuzzHeadTowardTurnThrottle = ini.GetValueFloat(0),
        ["buzz_head_toward_roll_throttle"] = (block, ini) => block.BuzzHeadTowardRollThrottle = ini.GetValueFloat(0),
        ["buzz_head_toward_roll_flip_direction"] = (block, ini) => block.BuzzHeadTowardRollFlipDirection = ReadBool(ini),
        ["buzz_slide_throttle"] = (block, ini) => block.BuzzSlideThrottle = ini.GetValueFloat(0),
        ["buzz_slide_interval_time"] = (block, ini) => block.BuzzSlideIntervalTime = ini.GetValueFloat(0),
        ["buzz_slide_interval_time_variance_percent"] = (block, ini) => block.BuzzSlideIntervalTimeVariancePercent = ini.GetValueFloat(0),
        ["buzz_dodge_direction_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
            {
                block.BuzzDodgeDirectionWeight[direction] = weight;
            }
        },
        ["buzz_dodge_turn_throttle"] = (block, ini) => block.BuzzDodgeTurnThrottle = ini.GetValueFloat(0),
        ["buzz_dodge_cone_angle"] = (block, ini) => block.BuzzDodgeConeAngle = ReadAngle(ini),
        ["buzz_dodge_cone_angle_variance_percent"] = (block, ini) => block.BuzzDodgeConeAngleVariancePercent = ini.GetValueFloat(0),
        ["buzz_dodge_waggle_axis_cone_angle"] = (block, ini) => block.BuzzDodgeWaggleAxisConeAngle = ReadAngle(ini),
        ["buzz_dodge_roll_angle"] = (block, ini) => block.BuzzDodgeRollAngle = ReadAngle(ini),
        ["buzz_dodge_interval_time"] = (block, ini) => block.BuzzDodgeIntervalTime = ini.GetValueFloat(0),
        ["buzz_dodge_interval_time_variance_percent"] = (block, ini) => block.BuzzDodgeIntervalTimeVariancePercent = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.BuzzPassByUse> s_buzzPassByFields = new()
    {
        ["buzz_pass_by_style_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_buzzPassByStyles) is (PassByStyle style, float weight))
            {
                block.BuzzPassByStyleWeight[(int)style] = weight;
            }
        },
        ["buzz_distance_to_pass_by"] = (block, ini) => block.BuzzDistanceToPassBy = ini.GetValueFloat(0),
        ["buzz_pass_by_time"] = (block, ini) => block.BuzzPassByTime = ini.GetValueFloat(0),
        ["buzz_break_direction_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
            {
                block.BuzzBreakDirectionWeight[direction] = weight;
            }
        },
        ["buzz_break_turn_throttle"] = (block, ini) => block.BuzzBreakTurnThrottle = ini.GetValueFloat(0),
        ["buzz_pass_by_roll_throttle"] = (block, ini) => block.BuzzPassByRollThrottle = ini.GetValueFloat(0),
        ["buzz_drop_bomb_on_pass_by"] = (block, ini) => block.BuzzDropBombOnPassBy = ReadBool(ini),
    };

    private static readonly IniFields<ShipAi.Personality.TrailUse> s_trailFields = new()
    {
        ["trail_lock_cone_angle"] = (block, ini) => block.TrailLockConeAngle = ReadAngle(ini),
        ["trail_break_time"] = (block, ini) => block.TrailBreakTime = ini.GetValueFloat(0),
        ["trail_min_no_lock_time"] = (block, ini) => block.TrailMinNoLockTime = ini.GetValueFloat(0),
        ["trail_break_roll_throttle"] = (block, ini) => block.TrailBreakRollThrottle = ini.GetValueFloat(0),
        ["trail_break_afterburner"] = (block, ini) => block.TrailBreakAfterburner = ReadBool(ini),
        ["trail_max_turn_throttle"] = (block, ini) => block.TrailMaxTurnThrottle = ini.GetValueFloat(0),
        ["trail_distance"] = (block, ini) => block.TrailDistance = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.StrafeUse> s_strafeFields = new()
    {
        ["strafe_run_away_distance"] = (block, ini) => block.StrafeRunAwayDistance = ini.GetValueFloat(0),
        ["strafe_attack_throttle"] = (block, ini) => block.StrafeAttackThrottle = ini.GetValueFloat(0),
        ["strafe_turn_throttle"] = (block, ini) => block.StrafeTurnThrottle = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.EngineKillUse> s_engineKillFields = new()
    {
        ["engine_kill_search_time"] = (block, ini) => block.EngineKillSearchTime = ini.GetValueFloat(0),
        ["engine_kill_face_time"] = (block, ini) => block.EngineKillFaceTime = ini.GetValueFloat(0),
        ["engine_kill_use_afterburner"] = (block, ini) => block.EngineKillUseAfterburner = ReadBool(ini),
        ["engine_kill_afterburner_time"] = (block, ini) => block.EngineKillAfterburnerTime = ini.GetValueFloat(0),
        ["engine_kill_max_target_distance"] = (block, ini) => block.EngineKillMaxTargetDistance = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.RepairUse> s_repairFields = new()
    {
        ["use_shield_repair_pre_delay"] = (block, ini) => block.UseShieldRepairPreDelay = ini.GetValueFloat(0),
        ["use_shield_repair_post_delay"] = (block, ini) => block.UseShieldRepairPostDelay = ini.GetValueFloat(0),
        ["use_shield_repair_at_damage_percent"] = (block, ini) => block.UseShieldRepairAtDamagePercent = ini.GetValueFloat(0),
        ["use_hull_repair_pre_delay"] = (block, ini) => block.UseHullRepairPreDelay = ini.GetValueFloat(0),
        ["use_hull_repair_post_delay"] = (block, ini) => block.UseHullRepairPostDelay = ini.GetValueFloat(0),
        ["use_hull_repair_at_damage_percent"] = (block, ini) => block.UseHullRepairAtDamagePercent = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.GunUse> s_gunFields = new()
    {
        ["gun_fire_interval_time"] = (block, ini) => block.GunFireIntervalTime = ini.GetValueFloat(0),
        ["gun_fire_interval_variance_percent"] = (block, ini) => block.GunFireIntervalVariancePercent = ini.GetValueFloat(0),
        ["gun_fire_burst_interval_time"] = (block, ini) => block.GunFireBurstIntervalTime = ini.GetValueFloat(0),
        ["gun_fire_burst_interval_variance_percent"] = (block, ini) => block.GunFireBurstIntervalVariancePercent = ini.GetValueFloat(0),
        ["auto_turret_burst_interval_variance_percent"] = (block, ini) => block.AutoTurretBurstIntervalVariancePercent = ini.GetValueFloat(0),
        ["gun_fire_no_burst_interval_time"] = (block, ini) => block.GunFireNoBurstIntervalTime = ini.GetValueFloat(0),
        ["gun_fire_accuracy_cone_angle"] = (block, ini) => block.GunFireAccuracyConeAngle = ReadAngle(ini),
        ["gun_fire_accuracy_power"] = (block, ini) => block.GunFireAccuracyPower = ini.GetValueFloat(0),
        ["gun_fire_accuracy_power_npc"] = (block, ini) => block.GunFireAccuracyPowerNpc = ini.GetValueFloat(0),
        ["gun_target_point_switch_time"] = (block, ini) => block.GunTargetPointSwitchTime = ini.GetValueFloat(0),
        ["gun_range_threshold"] = (block, ini) => block.GunRangeThreshold = ini.GetValueFloat(0),
        ["gun_range_threshold_variance_percent"] = (block, ini) => block.GunRangeThresholdVariancePercent = ini.GetValueFloat(0),
        ["auto_turret_interval_time"] = (block, ini) => block.AutoTurretIntervalTime = ini.GetValueFloat(0),
        ["auto_turret_burst_interval_time"] = (block, ini) => block.AutoTurretBurstIntervalTime = ini.GetValueFloat(0),
        ["auto_turret_no_burst_interval_time"] = (block, ini) => block.AutoTurretNoBurstIntervalTime = ini.GetValueFloat(0),
        ["fire_style"] = (block, ini) =>
        {
            FireStyle style = FireStyle.Single;
            Archetype.FindName(s_fireStyles.AsSpan(), ini.GetValueString(), ref style);
            block.FireStyle = style;
        },
    };

    private static readonly IniFields<ShipAi.Personality.MineUse> s_mineFields = new()
    {
        ["mine_launch_cone_angle"] = (block, ini) => block.MineLaunchConeAngle = ReadAngle(ini),
        ["mine_launch_range"] = (block, ini) => block.MineLaunchRange = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.MissileUse> s_missileFields = new()
    {
        ["missile_launch_range"] = (block, ini) => block.MissileLaunchRange = ini.GetValueFloat(0),
        ["missile_launch_interval_time"] = (block, ini) => block.MissileLaunchIntervalTime = ini.GetValueFloat(0),
        ["missile_launch_interval_variance_percent"] = (block, ini) => block.MissileLaunchIntervalVariancePercent = ini.GetValueFloat(0),
        ["missile_launch_cone_angle"] = (block, ini) => block.MissileLaunchConeAngle = ReadAngle(ini),
        ["anti_cruise_missile_min_distance"] = (block, ini) => block.AntiCruiseMissileMinDistance = ini.GetValueFloat(0),
        ["anti_cruise_missile_max_distance"] = (block, ini) => block.AntiCruiseMissileMaxDistance = ini.GetValueFloat(0),
        ["anti_cruise_missile_pre_fire_delay"] = (block, ini) => block.AntiCruiseMissilePreFireDelay = ini.GetValueFloat(0),
        ["anti_cruise_missile_interval_time"] = (block, ini) => block.AntiCruiseMissileIntervalTime = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.DamageReactionSettings> s_damageReactionFields = new()
    {
        ["evade_break_damage_trigger_percent"] = (block, ini) => block.EvadeBreakDamageTriggerPercent = ini.GetValueFloat(0),
        ["evade_dodge_more_damage_trigger_percent"] = (block, ini) => block.EvadeDodgeMoreDamageTriggerPercent = ini.GetValueFloat(0),
        ["drop_mines_damage_trigger_percent"] = (block, ini) => block.DropMinesDamageTriggerPercent = ini.GetValueFloat(0),
        ["drop_mines_damage_trigger_time"] = (block, ini) => block.DropMinesDamageTriggerTime = ini.GetValueFloat(0),
        ["engine_kill_face_damage_trigger_percent"] = (block, ini) => block.EngineKillFaceDamageTriggerPercent = ini.GetValueFloat(0),
        ["engine_kill_face_damage_trigger_time"] = (block, ini) => block.EngineKillFaceDamageTriggerTime = ini.GetValueFloat(0),
        ["roll_damage_trigger_percent"] = (block, ini) => block.RollDamageTriggerPercent = ini.GetValueFloat(0),
        ["roll_damage_trigger_time"] = (block, ini) => block.RollDamageTriggerTime = ini.GetValueFloat(0),
        ["afterburner_damage_trigger_percent"] = (block, ini) => block.AfterburnerDamageTriggerPercent = ini.GetValueFloat(0),
        ["afterburner_damage_trigger_time"] = (block, ini) => block.AfterburnerDamageTriggerTime = ini.GetValueFloat(0),
        ["brake_reverse_damage_trigger_percent"] = (block, ini) => block.BrakeReverseDamageTriggerPercent = ini.GetValueFloat(0),
        ["fire_guns_damage_trigger_percent"] = (block, ini) => block.FireGunsDamageTriggerPercent = ini.GetValueFloat(0),
        ["fire_guns_damage_trigger_time"] = (block, ini) => block.FireGunsDamageTriggerTime = ini.GetValueFloat(0),
        ["fire_missiles_damage_trigger_percent"] = (block, ini) => block.FireMissilesDamageTriggerPercent = ini.GetValueFloat(0),
        ["fire_missiles_damage_trigger_time"] = (block, ini) => block.FireMissilesDamageTriggerTime = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.MissileReactionSettings> s_missileReactionFields = new()
    {
        ["evade_missile_distance"] = (block, ini) => block.EvadeMissileDistance = ini.GetValueFloat(0),
        ["evade_break_missile_reaction_time"] = (block, ini) => block.EvadeBreakMissileReactionTime = ini.GetValueFloat(0),
        ["evade_slide_missile_reaction_time"] = (block, ini) => block.EvadeSlideMissileReactionTime = ini.GetValueFloat(0),
        ["evade_afterburn_missile_reaction_time"] = (block, ini) => block.EvadeAfterburnMissileReactionTime = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.CountermeasureUse> s_countermeasureFields = new()
    {
        ["countermeasure_active_time"] = (block, ini) => block.CountermeasureActiveTime = ini.GetValueFloat(0),
        ["countermeasure_unactive_time"] = (block, ini) => block.CountermeasureUnactiveTime = ini.GetValueFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.FormationUse> s_formationFields = new()
    {
        ["force_attack_formation_active_time"] = (block, ini) => block.ForceAttackFormationActiveTime = ini.GetValueFloat(0),
        ["force_attack_formation_unactive_time"] = (block, ini) => block.ForceAttackFormationUnactiveTime = ini.GetValueFloat(0),
        ["break_formation_damage_trigger_percent"] = (block, ini) => block.BreakFormationDamageTriggerPercent = ini.GetValueFloat(0),
        ["break_formation_damage_trigger_time"] = (block, ini) => block.BreakFormationDamageTriggerTime = ini.GetValueFloat(0),
        ["break_apart_formation_damage_trigger_percent"] = (block, ini) => block.BreakApartFormationDamageTriggerPercent = ini.GetValueFloat(0),
        ["break_apart_formation_damage_trigger_time"] = (block, ini) => block.BreakApartFormationDamageTriggerTime = ini.GetValueFloat(0),
        ["break_formation_missile_reaction_time"] = (block, ini) => block.BreakFormationMissileReactionTime = ini.GetValueFloat(0),
        ["break_apart_formation_missile_reaction_time"] = (block, ini) => block.BreakApartFormationMissileReactionTime = ini.GetValueFloat(0),
        ["break_apart_formation_on_buzz_head_toward"] = (block, ini) => block.BreakApartFormationOnBuzzHeadToward = ReadBool(ini),
        ["break_formation_on_buzz_head_toward_time"] = (block, ini) => block.BreakFormationOnBuzzHeadTowardTime = ini.GetValueFloat(0),
        ["regroup_formation_on_buzz_head_toward"] = (block, ini) => block.RegroupFormationOnBuzzHeadToward = ReadBool(ini),
        ["break_apart_formation_on_buzz_pass_by"] = (block, ini) => block.BreakApartFormationOnBuzzPassBy = ReadBool(ini),
        ["break_formation_on_buzz_pass_by_time"] = (block, ini) => block.BreakFormationOnBuzzPassByTime = ini.GetValueFloat(0),
        ["regroup_formation_on_buzz_pass_by"] = (block, ini) => block.RegroupFormationOnBuzzPassBy = ReadBool(ini),
        ["break_apart_formation_on_evade_dodge"] = (block, ini) => block.BreakApartFormationOnEvadeDodge = ReadBool(ini),
        ["break_formation_on_evade_dodge_time"] = (block, ini) => block.BreakFormationOnEvadeDodgeTime = ini.GetValueFloat(0),
        ["regroup_formation_on_evade_dodge"] = (block, ini) => block.RegroupFormationOnEvadeDodge = ReadBool(ini),
        ["break_apart_formation_on_evade_break"] = (block, ini) => block.BreakApartFormationOnEvadeBreak = ReadBool(ini),
        ["break_formation_on_evade_break_time"] = (block, ini) => block.BreakFormationOnEvadeBreakTime = ini.GetValueFloat(0),
        ["regroup_formation_on_evade_break"] = (block, ini) => block.RegroupFormationOnEvadeBreak = ReadBool(ini),
        ["formation_exit_mode"] = (block, ini) => Archetype.FindName(s_formationExitModes.AsSpan(), ini.GetValueString(), ref block.FormationExitMode),
        ["formation_exit_top_turn_break_away_throttle"] = (block, ini) => block.FormationExitTopTurnBreakAwayThrottle = ini.GetValueFloat(0),
        ["formation_exit_roll_outrun_throttle"] = (block, ini) => block.FormationExitRollOutrunThrottle = ini.GetValueFloat(0),
        ["formation_exit_max_time"] = (block, ini) => block.FormationExitMaxTime = ini.GetValueFloat(0),
        ["leader_makes_me_tougher"] = (block, ini) => block.LeaderMakesMeTougher = ReadBool(ini),
    };

    public static void ReadJobBlock(IniFileReader ini, ShipAi.Personality.JobSettings block, ref IdString nickname)
    {
        int attackPreferenceCount = 0;

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("attack_preference"))
            {
                ReadAttackPreference(block, ini, attackPreferenceCount);
                attackPreferenceCount++;
            }
            else
            {
                s_jobFields.Read(ini, block);
            }
        }
    }

    private static readonly IniFields<ShipAi.Personality.JobSettings> s_jobFields = new()
    {
        ["loot_preference"] = (block, ini) => block.LootPreference = ReadLootPreference(ini.GetValueString()),
        ["loot_flee_threshold"] = (block, ini) => block.LootFleeThreshold = ReadToughness(ini),
        ["flee_scene_threat_style"] = (block, ini) => block.FleeSceneThreatStyle = ReadToughness(ini),
        ["flee_when_hull_damaged_percent"] = (block, ini) => block.FleeWhenHullDamagedPercent = ini.GetValueFloat(0),
        ["flee_when_leader_flees_style"] = (block, ini) => block.FleeWhenLeaderFleesStyle = ReadBool(ini),
        ["flee_no_weapons_style"] = (block, ini) => block.FleeNoWeaponsStyle = ReadBool(ini),
        ["scene_toughness_threshold"] = (block, ini) => block.SceneToughnessThreshold = ReadToughness(ini),
        ["wait_for_leader_target"] = (block, ini) => block.WaitForLeaderTarget = ReadBool(ini),
        ["maximum_leader_target_distance"] = (block, ini) => block.MaximumLeaderTargetDistance = ini.GetValueFloat(0),
        ["attack_order"] = (block, ini) => ReadAttackOrder(block, ini.GetValueString()),
        ["attack_subtarget_order"] = (block, ini) => ReadAttackSubtargetOrder(block, ini.GetValueString()),
        ["field_targeting"] = (block, ini) =>
        {
            FieldTargeting targeting = FieldTargeting.LowDensity;
            Archetype.FindName(s_fieldTargetings.AsSpan(), ini.GetValueString(), ref targeting);
            block.FieldTargeting = targeting;
        },
        ["force_attack_formation"] = (block, ini) =>
        {
            block.ForceAttackFormation = ReadBool(ini);
            block.ForceAttackFormationUsed = true;
        },
        ["allow_player_targeting"] = (block, ini) => block.AllowPlayerTargeting = ReadBool(ini),
    };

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
        if (value.IndexOf("LT_ALL", StringComparison.Ordinal) >= 0)
        {
            return LootPreference.All;
        }
        if (value.IndexOf("LT_NONE", StringComparison.Ordinal) >= 0)
        {
            return LootPreference.None;
        }

        return new LootPreference(
            Commodities: value.IndexOf("LT_COMMODITIES", StringComparison.Ordinal) >= 0,
            Equipment: value.IndexOf("LT_EQUIPMENT", StringComparison.Ordinal) >= 0,
            Potions: value.IndexOf("LT_POTIONS", StringComparison.Ordinal) >= 0);
    }
}
