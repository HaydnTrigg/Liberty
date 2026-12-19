using System;
using System.Collections.Immutable;
using Liberty.Game.Common;
using Liberty.Game.Common.Ai;
using Liberty.Game.Server;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Personalities;

public static class PersonalityBlocks
{
    public static void ReadEvadeDodgeBlock(IniReader ini, ShipAi.Personality.EvadeDodgeUse block, ref IdString nickname) => ReadBlock(ini, s_evadeDodgeFields, block, ref nickname);

    public static void ReadEvadeBreakBlock(IniReader ini, ShipAi.Personality.EvadeBreakUse block, ref IdString nickname) => ReadBlock(ini, s_evadeBreakFields, block, ref nickname);

    public static void ReadBuzzHeadTowardBlock(IniReader ini, ShipAi.Personality.BuzzHeadTowardUse block, ref IdString nickname) => ReadBlock(ini, s_buzzHeadTowardFields, block, ref nickname);

    public static void ReadBuzzPassByBlock(IniReader ini, ShipAi.Personality.BuzzPassByUse block, ref IdString nickname) => ReadBlock(ini, s_buzzPassByFields, block, ref nickname);

    public static void ReadTrailBlock(IniReader ini, ShipAi.Personality.TrailUse block, ref IdString nickname) => ReadBlock(ini, s_trailFields, block, ref nickname);

    public static void ReadStrafeBlock(IniReader ini, ShipAi.Personality.StrafeUse block, ref IdString nickname) => ReadBlock(ini, s_strafeFields, block, ref nickname);

    public static void ReadEngineKillBlock(IniReader ini, ShipAi.Personality.EngineKillUse block, ref IdString nickname) => ReadBlock(ini, s_engineKillFields, block, ref nickname);

    public static void ReadRepairBlock(IniReader ini, ShipAi.Personality.RepairUse block, ref IdString nickname) => ReadBlock(ini, s_repairFields, block, ref nickname);

    public static void ReadGunBlock(IniReader ini, ShipAi.Personality.GunUse block, ref IdString nickname) => ReadBlock(ini, s_gunFields, block, ref nickname);

    public static void ReadMineBlock(IniReader ini, ShipAi.Personality.MineUse block, ref IdString nickname) => ReadBlock(ini, s_mineFields, block, ref nickname);

    public static void ReadMissileBlock(IniReader ini, ShipAi.Personality.MissileUse block, ref IdString nickname) => ReadBlock(ini, s_missileFields, block, ref nickname);

    public static void ReadDamageReactionBlock(IniReader ini, ShipAi.Personality.DamageReactionSettings block, ref IdString nickname) => ReadBlock(ini, s_damageReactionFields, block, ref nickname);

    public static void ReadMissileReactionBlock(IniReader ini, ShipAi.Personality.MissileReactionSettings block, ref IdString nickname) => ReadBlock(ini, s_missileReactionFields, block, ref nickname);

    public static void ReadCountermeasureBlock(IniReader ini, ShipAi.Personality.CountermeasureUse block, ref IdString nickname) => ReadBlock(ini, s_countermeasureFields, block, ref nickname);

    public static void ReadFormationBlock(IniReader ini, ShipAi.Personality.FormationUse block, ref IdString nickname) => ReadBlock(ini, s_formationFields, block, ref nickname);

    private static void ReadBlock<T>(IniReader ini, IniFields<T> fields, T block, ref IdString nickname)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.Value);
            }
            else
            {
                fields.Read(ini, block);
            }
        }
    }

    private static readonly IniFields<ShipAi.Personality.EvadeDodgeUse> s_evadeDodgeFields = new()
    {
        ["evade_activate_range"] = (block, ini) => block.EvadeActivateRange = ini.GetFloat(0),
        ["evade_dodge_cone_angle"] = (block, ini) => block.EvadeDodgeConeAngle = ReadAngle(ini),
        ["evade_dodge_cone_angle_variance_percent"] = (block, ini) => block.EvadeDodgeConeAngleVariancePercent = ini.GetFloat(0),
        ["evade_dodge_waggle_axis_cone_angle"] = (block, ini) => block.EvadeDodgeWaggleAxisConeAngle = ReadAngle(ini),
        ["evade_dodge_roll_angle"] = (block, ini) => block.EvadeDodgeRollAngle = ReadAngle(ini),
        ["evade_dodge_interval_time"] = (block, ini) => block.EvadeDodgeIntervalTime = ini.GetFloat(0),
        ["evade_dodge_interval_time_variance_percent"] = (block, ini) => block.EvadeDodgeIntervalTimeVariancePercent = ini.GetFloat(0),
        ["evade_dodge_distance"] = (block, ini) => block.EvadeDodgeDistance = ini.GetFloat(0),
        ["evade_dodge_time"] = (block, ini) => block.EvadeDodgeTime = ini.GetFloat(0),
        ["evade_dodge_slide_throttle"] = (block, ini) => block.EvadeDodgeSlideThrottle = ini.GetFloat(0),
        ["evade_dodge_turn_throttle"] = (block, ini) => block.EvadeDodgeTurnThrottle = ini.GetFloat(0),
        ["evade_dodge_corkscrew_roll_throttle"] = (block, ini) => block.EvadeDodgeCorkscrewRollThrottle = ini.GetFloat(0),
        ["evade_dodge_corkscrew_roll_flip_direction"] = (block, ini) => block.EvadeDodgeCorkscrewRollFlipDirection = ReadBool(ini),
        ["evade_dodge_corkscrew_turn_throttle"] = (block, ini) => block.EvadeDodgeCorkscrewTurnThrottle = ini.GetFloat(0),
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
        ["evade_break_time"] = (block, ini) => block.EvadeBreakTime = ini.GetFloat(0),
        ["evade_break_interval_time"] = (block, ini) => block.EvadeBreakIntervalTime = ini.GetFloat(0),
        ["evade_break_afterburner_delay"] = (block, ini) => block.EvadeBreakAfterburnerDelay = ini.GetFloat(0),
        ["evade_break_afterburner_delay_variance_percent"] = (block, ini) => block.EvadeBreakAfterburnerDelayVariancePercent = ini.GetFloat(0),
        ["evade_break_direction_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
            {
                block.EvadeBreakDirectionWeight[direction] = weight;
            }
        },
        ["evade_break_roll_throttle"] = (block, ini) => block.EvadeBreakRollThrottle = ini.GetFloat(0),
        ["evade_break_turn_throttle"] = (block, ini) => block.EvadeBreakTurnThrottle = ini.GetFloat(0),
        ["evade_break_style_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_evadeBreakStyles) is (BreakAwayStyle style, float weight))
            {
                block.EvadeBreakStyleWeight[(int)style] = weight;
            }
        },
        ["evade_break_attempt_reverse_time"] = (block, ini) => block.EvadeBreakAttemptReverseTime = ini.GetFloat(0),
        ["evade_break_reverse_distance"] = (block, ini) => block.EvadeBreakReverseDistance = ini.GetFloat(0),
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
        ["buzz_min_distance_to_head_toward"] = (block, ini) => block.BuzzMinDistanceToHeadToward = ini.GetFloat(0),
        ["buzz_min_distance_to_head_toward_variance_percent"] = (block, ini) => block.BuzzMinDistanceToHeadTowardVariancePercent = ini.GetFloat(0),
        ["buzz_max_time_to_head_away"] = (block, ini) => block.BuzzMaxTimeToHeadAway = ini.GetFloat(0),
        ["buzz_head_toward_engine_throttle"] = (block, ini) => block.BuzzHeadTowardEngineThrottle = ini.GetFloat(0),
        ["buzz_head_toward_turn_throttle"] = (block, ini) => block.BuzzHeadTowardTurnThrottle = ini.GetFloat(0),
        ["buzz_head_toward_roll_throttle"] = (block, ini) => block.BuzzHeadTowardRollThrottle = ini.GetFloat(0),
        ["buzz_head_toward_roll_flip_direction"] = (block, ini) => block.BuzzHeadTowardRollFlipDirection = ReadBool(ini),
        ["buzz_slide_throttle"] = (block, ini) => block.BuzzSlideThrottle = ini.GetFloat(0),
        ["buzz_slide_interval_time"] = (block, ini) => block.BuzzSlideIntervalTime = ini.GetFloat(0),
        ["buzz_slide_interval_time_variance_percent"] = (block, ini) => block.BuzzSlideIntervalTimeVariancePercent = ini.GetFloat(0),
        ["buzz_dodge_direction_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
            {
                block.BuzzDodgeDirectionWeight[direction] = weight;
            }
        },
        ["buzz_dodge_turn_throttle"] = (block, ini) => block.BuzzDodgeTurnThrottle = ini.GetFloat(0),
        ["buzz_dodge_cone_angle"] = (block, ini) => block.BuzzDodgeConeAngle = ReadAngle(ini),
        ["buzz_dodge_cone_angle_variance_percent"] = (block, ini) => block.BuzzDodgeConeAngleVariancePercent = ini.GetFloat(0),
        ["buzz_dodge_waggle_axis_cone_angle"] = (block, ini) => block.BuzzDodgeWaggleAxisConeAngle = ReadAngle(ini),
        ["buzz_dodge_roll_angle"] = (block, ini) => block.BuzzDodgeRollAngle = ReadAngle(ini),
        ["buzz_dodge_interval_time"] = (block, ini) => block.BuzzDodgeIntervalTime = ini.GetFloat(0),
        ["buzz_dodge_interval_time_variance_percent"] = (block, ini) => block.BuzzDodgeIntervalTimeVariancePercent = ini.GetFloat(0),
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
        ["buzz_distance_to_pass_by"] = (block, ini) => block.BuzzDistanceToPassBy = ini.GetFloat(0),
        ["buzz_pass_by_time"] = (block, ini) => block.BuzzPassByTime = ini.GetFloat(0),
        ["buzz_break_direction_weight"] = (block, ini) =>
        {
            if (ReadWeight(ini, s_directions) is (PickedDirection direction, float weight))
            {
                block.BuzzBreakDirectionWeight[direction] = weight;
            }
        },
        ["buzz_break_turn_throttle"] = (block, ini) => block.BuzzBreakTurnThrottle = ini.GetFloat(0),
        ["buzz_pass_by_roll_throttle"] = (block, ini) => block.BuzzPassByRollThrottle = ini.GetFloat(0),
        ["buzz_drop_bomb_on_pass_by"] = (block, ini) => block.BuzzDropBombOnPassBy = ReadBool(ini),
    };

    private static readonly IniFields<ShipAi.Personality.TrailUse> s_trailFields = new()
    {
        ["trail_lock_cone_angle"] = (block, ini) => block.TrailLockConeAngle = ReadAngle(ini),
        ["trail_break_time"] = (block, ini) => block.TrailBreakTime = ini.GetFloat(0),
        ["trail_min_no_lock_time"] = (block, ini) => block.TrailMinNoLockTime = ini.GetFloat(0),
        ["trail_break_roll_throttle"] = (block, ini) => block.TrailBreakRollThrottle = ini.GetFloat(0),
        ["trail_break_afterburner"] = (block, ini) => block.TrailBreakAfterburner = ReadBool(ini),
        ["trail_max_turn_throttle"] = (block, ini) => block.TrailMaxTurnThrottle = ini.GetFloat(0),
        ["trail_distance"] = (block, ini) => block.TrailDistance = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.StrafeUse> s_strafeFields = new()
    {
        ["strafe_run_away_distance"] = (block, ini) => block.StrafeRunAwayDistance = ini.GetFloat(0),
        ["strafe_attack_throttle"] = (block, ini) => block.StrafeAttackThrottle = ini.GetFloat(0),
        ["strafe_turn_throttle"] = (block, ini) => block.StrafeTurnThrottle = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.EngineKillUse> s_engineKillFields = new()
    {
        ["engine_kill_search_time"] = (block, ini) => block.EngineKillSearchTime = ini.GetFloat(0),
        ["engine_kill_face_time"] = (block, ini) => block.EngineKillFaceTime = ini.GetFloat(0),
        ["engine_kill_use_afterburner"] = (block, ini) => block.EngineKillUseAfterburner = ReadBool(ini),
        ["engine_kill_afterburner_time"] = (block, ini) => block.EngineKillAfterburnerTime = ini.GetFloat(0),
        ["engine_kill_max_target_distance"] = (block, ini) => block.EngineKillMaxTargetDistance = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.RepairUse> s_repairFields = new()
    {
        ["use_shield_repair_pre_delay"] = (block, ini) => block.UseShieldRepairPreDelay = ini.GetFloat(0),
        ["use_shield_repair_post_delay"] = (block, ini) => block.UseShieldRepairPostDelay = ini.GetFloat(0),
        ["use_shield_repair_at_damage_percent"] = (block, ini) => block.UseShieldRepairAtDamagePercent = ini.GetFloat(0),
        ["use_hull_repair_pre_delay"] = (block, ini) => block.UseHullRepairPreDelay = ini.GetFloat(0),
        ["use_hull_repair_post_delay"] = (block, ini) => block.UseHullRepairPostDelay = ini.GetFloat(0),
        ["use_hull_repair_at_damage_percent"] = (block, ini) => block.UseHullRepairAtDamagePercent = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.GunUse> s_gunFields = new()
    {
        ["gun_fire_interval_time"] = (block, ini) => block.GunFireIntervalTime = ini.GetFloat(0),
        ["gun_fire_interval_variance_percent"] = (block, ini) => block.GunFireIntervalVariancePercent = ini.GetFloat(0),
        ["gun_fire_burst_interval_time"] = (block, ini) => block.GunFireBurstIntervalTime = ini.GetFloat(0),
        ["gun_fire_burst_interval_variance_percent"] = (block, ini) => block.GunFireBurstIntervalVariancePercent = ini.GetFloat(0),
        ["auto_turret_burst_interval_variance_percent"] = (block, ini) => block.AutoTurretBurstIntervalVariancePercent = ini.GetFloat(0),
        ["gun_fire_no_burst_interval_time"] = (block, ini) => block.GunFireNoBurstIntervalTime = ini.GetFloat(0),
        ["gun_fire_accuracy_cone_angle"] = (block, ini) => block.GunFireAccuracyConeAngle = ReadAngle(ini),
        ["gun_fire_accuracy_power"] = (block, ini) => block.GunFireAccuracyPower = ini.GetFloat(0),
        ["gun_fire_accuracy_power_npc"] = (block, ini) => block.GunFireAccuracyPowerNpc = ini.GetFloat(0),
        ["gun_target_point_switch_time"] = (block, ini) => block.GunTargetPointSwitchTime = ini.GetFloat(0),
        ["gun_range_threshold"] = (block, ini) => block.GunRangeThreshold = ini.GetFloat(0),
        ["gun_range_threshold_variance_percent"] = (block, ini) => block.GunRangeThresholdVariancePercent = ini.GetFloat(0),
        ["auto_turret_interval_time"] = (block, ini) => block.AutoTurretIntervalTime = ini.GetFloat(0),
        ["auto_turret_burst_interval_time"] = (block, ini) => block.AutoTurretBurstIntervalTime = ini.GetFloat(0),
        ["auto_turret_no_burst_interval_time"] = (block, ini) => block.AutoTurretNoBurstIntervalTime = ini.GetFloat(0),
        ["fire_style"] = (block, ini) =>
        {
            FireStyle style = FireStyle.Single;
            Archetype.FindName(s_fireStyles.AsSpan(), ini.Value, ref style);
            block.FireStyle = style;
        },
    };

    private static readonly IniFields<ShipAi.Personality.MineUse> s_mineFields = new()
    {
        ["mine_launch_cone_angle"] = (block, ini) => block.MineLaunchConeAngle = ReadAngle(ini),
        ["mine_launch_range"] = (block, ini) => block.MineLaunchRange = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.MissileUse> s_missileFields = new()
    {
        ["missile_launch_range"] = (block, ini) => block.MissileLaunchRange = ini.GetFloat(0),
        ["missile_launch_interval_time"] = (block, ini) => block.MissileLaunchIntervalTime = ini.GetFloat(0),
        ["missile_launch_interval_variance_percent"] = (block, ini) => block.MissileLaunchIntervalVariancePercent = ini.GetFloat(0),
        ["missile_launch_cone_angle"] = (block, ini) => block.MissileLaunchConeAngle = ReadAngle(ini),
        ["anti_cruise_missile_min_distance"] = (block, ini) => block.AntiCruiseMissileMinDistance = ini.GetFloat(0),
        ["anti_cruise_missile_max_distance"] = (block, ini) => block.AntiCruiseMissileMaxDistance = ini.GetFloat(0),
        ["anti_cruise_missile_pre_fire_delay"] = (block, ini) => block.AntiCruiseMissilePreFireDelay = ini.GetFloat(0),
        ["anti_cruise_missile_interval_time"] = (block, ini) => block.AntiCruiseMissileIntervalTime = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.DamageReactionSettings> s_damageReactionFields = new()
    {
        ["evade_break_damage_trigger_percent"] = (block, ini) => block.EvadeBreakDamageTriggerPercent = ini.GetFloat(0),
        ["evade_dodge_more_damage_trigger_percent"] = (block, ini) => block.EvadeDodgeMoreDamageTriggerPercent = ini.GetFloat(0),
        ["drop_mines_damage_trigger_percent"] = (block, ini) => block.DropMinesDamageTriggerPercent = ini.GetFloat(0),
        ["drop_mines_damage_trigger_time"] = (block, ini) => block.DropMinesDamageTriggerTime = ini.GetFloat(0),
        ["engine_kill_face_damage_trigger_percent"] = (block, ini) => block.EngineKillFaceDamageTriggerPercent = ini.GetFloat(0),
        ["engine_kill_face_damage_trigger_time"] = (block, ini) => block.EngineKillFaceDamageTriggerTime = ini.GetFloat(0),
        ["roll_damage_trigger_percent"] = (block, ini) => block.RollDamageTriggerPercent = ini.GetFloat(0),
        ["roll_damage_trigger_time"] = (block, ini) => block.RollDamageTriggerTime = ini.GetFloat(0),
        ["afterburner_damage_trigger_percent"] = (block, ini) => block.AfterburnerDamageTriggerPercent = ini.GetFloat(0),
        ["afterburner_damage_trigger_time"] = (block, ini) => block.AfterburnerDamageTriggerTime = ini.GetFloat(0),
        ["brake_reverse_damage_trigger_percent"] = (block, ini) => block.BrakeReverseDamageTriggerPercent = ini.GetFloat(0),
        ["fire_guns_damage_trigger_percent"] = (block, ini) => block.FireGunsDamageTriggerPercent = ini.GetFloat(0),
        ["fire_guns_damage_trigger_time"] = (block, ini) => block.FireGunsDamageTriggerTime = ini.GetFloat(0),
        ["fire_missiles_damage_trigger_percent"] = (block, ini) => block.FireMissilesDamageTriggerPercent = ini.GetFloat(0),
        ["fire_missiles_damage_trigger_time"] = (block, ini) => block.FireMissilesDamageTriggerTime = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.MissileReactionSettings> s_missileReactionFields = new()
    {
        ["evade_missile_distance"] = (block, ini) => block.EvadeMissileDistance = ini.GetFloat(0),
        ["evade_break_missile_reaction_time"] = (block, ini) => block.EvadeBreakMissileReactionTime = ini.GetFloat(0),
        ["evade_slide_missile_reaction_time"] = (block, ini) => block.EvadeSlideMissileReactionTime = ini.GetFloat(0),
        ["evade_afterburn_missile_reaction_time"] = (block, ini) => block.EvadeAfterburnMissileReactionTime = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.CountermeasureUse> s_countermeasureFields = new()
    {
        ["countermeasure_active_time"] = (block, ini) => block.CountermeasureActiveTime = ini.GetFloat(0),
        ["countermeasure_unactive_time"] = (block, ini) => block.CountermeasureUnactiveTime = ini.GetFloat(0),
    };

    private static readonly IniFields<ShipAi.Personality.FormationUse> s_formationFields = new()
    {
        ["force_attack_formation_active_time"] = (block, ini) => block.ForceAttackFormationActiveTime = ini.GetFloat(0),
        ["force_attack_formation_unactive_time"] = (block, ini) => block.ForceAttackFormationUnactiveTime = ini.GetFloat(0),
        ["break_formation_damage_trigger_percent"] = (block, ini) => block.BreakFormationDamageTriggerPercent = ini.GetFloat(0),
        ["break_formation_damage_trigger_time"] = (block, ini) => block.BreakFormationDamageTriggerTime = ini.GetFloat(0),
        ["break_apart_formation_damage_trigger_percent"] = (block, ini) => block.BreakApartFormationDamageTriggerPercent = ini.GetFloat(0),
        ["break_apart_formation_damage_trigger_time"] = (block, ini) => block.BreakApartFormationDamageTriggerTime = ini.GetFloat(0),
        ["break_formation_missile_reaction_time"] = (block, ini) => block.BreakFormationMissileReactionTime = ini.GetFloat(0),
        ["break_apart_formation_missile_reaction_time"] = (block, ini) => block.BreakApartFormationMissileReactionTime = ini.GetFloat(0),
        ["break_apart_formation_on_buzz_head_toward"] = (block, ini) => block.BreakApartFormationOnBuzzHeadToward = ReadBool(ini),
        ["break_formation_on_buzz_head_toward_time"] = (block, ini) => block.BreakFormationOnBuzzHeadTowardTime = ini.GetFloat(0),
        ["regroup_formation_on_buzz_head_toward"] = (block, ini) => block.RegroupFormationOnBuzzHeadToward = ReadBool(ini),
        ["break_apart_formation_on_buzz_pass_by"] = (block, ini) => block.BreakApartFormationOnBuzzPassBy = ReadBool(ini),
        ["break_formation_on_buzz_pass_by_time"] = (block, ini) => block.BreakFormationOnBuzzPassByTime = ini.GetFloat(0),
        ["regroup_formation_on_buzz_pass_by"] = (block, ini) => block.RegroupFormationOnBuzzPassBy = ReadBool(ini),
        ["break_apart_formation_on_evade_dodge"] = (block, ini) => block.BreakApartFormationOnEvadeDodge = ReadBool(ini),
        ["break_formation_on_evade_dodge_time"] = (block, ini) => block.BreakFormationOnEvadeDodgeTime = ini.GetFloat(0),
        ["regroup_formation_on_evade_dodge"] = (block, ini) => block.RegroupFormationOnEvadeDodge = ReadBool(ini),
        ["break_apart_formation_on_evade_break"] = (block, ini) => block.BreakApartFormationOnEvadeBreak = ReadBool(ini),
        ["break_formation_on_evade_break_time"] = (block, ini) => block.BreakFormationOnEvadeBreakTime = ini.GetFloat(0),
        ["regroup_formation_on_evade_break"] = (block, ini) => block.RegroupFormationOnEvadeBreak = ReadBool(ini),
        ["formation_exit_mode"] = (block, ini) => Archetype.FindName(s_formationExitModes.AsSpan(), ini.Value, ref block.FormationExitMode),
        ["formation_exit_top_turn_break_away_throttle"] = (block, ini) => block.FormationExitTopTurnBreakAwayThrottle = ini.GetFloat(0),
        ["formation_exit_roll_outrun_throttle"] = (block, ini) => block.FormationExitRollOutrunThrottle = ini.GetFloat(0),
        ["formation_exit_max_time"] = (block, ini) => block.FormationExitMaxTime = ini.GetFloat(0),
        ["leader_makes_me_tougher"] = (block, ini) => block.LeaderMakesMeTougher = ReadBool(ini),
    };

    public static void ReadJobBlock(IniReader ini, ShipAi.Personality.JobSettings block, ref IdString nickname)
    {
        int attackPreferenceCount = 0;

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.Value);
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
        ["loot_preference"] = (block, ini) => block.LootPreference = ReadLootPreference(ini.Value),
        ["loot_flee_threshold"] = (block, ini) => block.LootFleeThreshold = ReadToughness(ini),
        ["flee_scene_threat_style"] = (block, ini) => block.FleeSceneThreatStyle = ReadToughness(ini),
        ["flee_when_hull_damaged_percent"] = (block, ini) => block.FleeWhenHullDamagedPercent = ini.GetFloat(0),
        ["flee_when_leader_flees_style"] = (block, ini) => block.FleeWhenLeaderFleesStyle = ReadBool(ini),
        ["flee_no_weapons_style"] = (block, ini) => block.FleeNoWeaponsStyle = ReadBool(ini),
        ["scene_toughness_threshold"] = (block, ini) => block.SceneToughnessThreshold = ReadToughness(ini),
        ["wait_for_leader_target"] = (block, ini) => block.WaitForLeaderTarget = ReadBool(ini),
        ["maximum_leader_target_distance"] = (block, ini) => block.MaximumLeaderTargetDistance = ini.GetFloat(0),
        ["attack_order"] = (block, ini) => ReadAttackOrder(block, ini.Value),
        ["attack_subtarget_order"] = (block, ini) => ReadAttackSubtargetOrder(block, ini.Value),
        ["field_targeting"] = (block, ini) =>
        {
            FieldTargeting targeting = FieldTargeting.LowDensity;
            Archetype.FindName(s_fieldTargetings.AsSpan(), ini.Value, ref targeting);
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

    internal static bool ReadBool(IniReader ini)
    {
        return StringToBool(ini.Value);
    }

    internal static float ReadAngle(IniReader ini)
    {
        return ini.GetFloat(0) * MathConstants.DegreesToRadians;
    }

    private static (T Choice, float Weight)? ReadWeight<T>(IniReader ini, ImmutableArray<Archetype.NameValue<T>> names)
        where T : struct, Enum
    {
        T choice = default;
        return Archetype.FindName(names.AsSpan(), ini.GetString(0), ref choice) ? (choice, ini.GetFloat(1)) : null;
    }

    internal static ShipAi.Personality.ToughnessType ReadToughness(IniReader ini)
    {
        ShipAi.Personality.ToughnessType toughness = ShipAi.Personality.ToughnessType.Equal;
        Archetype.FindName(s_toughnesses.AsSpan(), ini.Value, ref toughness);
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

    internal static void ReadAttackPreference(ShipAi.Personality.JobSettings block, IniReader ini, int index)
    {
        if (index >= block.AttackOrders.Length - 1)
        {
            return;
        }

        AttackTarget type = default;
        if (Archetype.FindName(s_attackTargets.AsSpan(), ini.GetString(0), ref type))
        {
            ref ShipAi.Personality.JobSettings.AttackOrder order = ref block.AttackOrders[index];
            order.Type = type;
            order.Distance = ini.GetFloat(1);

            string weapons = ini.GetString(2);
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
