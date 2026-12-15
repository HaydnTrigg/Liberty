using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Personalities;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using static System.FormattableString;

namespace Liberty.Game.Content;

public static class ContentCensus
{
    public static void WriteFormattedText(CensusWriter census, string key, FormattedText text)
    {
        using CensusScope scope = new(census, key);
        census.Integer("strid", text.StringId);

        byte[] buffer = new byte[(int)(text.GetFlattenedSize() + 16)];
        int size = text.Flatten(buffer, (uint)buffer.Length);
        string hex = "";
        for (int byteIndex = 0; byteIndex < size; byteIndex++)
        {
            string digits = $"{buffer[byteIndex]:x2}";
            hex += digits;
        }
        census.Text("flattened", hex);
    }

    public static void WriteVignetteTree(CensusWriter census)
    {
        VignetteDecisionTree? tree = ContentModule.Current._vignetteGenerator as VignetteDecisionTree;
        using CensusScope scope = new(census, "vignette_tree");
        census.Flag("present", tree != null);
        if (tree == null)
        {
            return;
        }

        census.Flag("built", tree._built);
        census.Hex("root", tree._root);
        {
            using CensusScope leaves = new(census, "leaf");
            census.Integer("count", tree._leaves.Count);
            for (int leafIndex = 0; leafIndex < tree._leaves.Count; leafIndex++)
            {
                string key = $"[{leafIndex}]";
                census.Hex(key, tree._leaves[leafIndex]);
            }
        }

        void WriteText(string key, EncounterText text)
        {
            using CensusScope element = new(census, key);
            census.Integer("strid", text.StringId);
            WriteFormattedText(census, "text", text.Text);
            census.Integer("params", text.Parameters.Count);
            for (int parameterIndex = 0; parameterIndex < text.Parameters.Count; parameterIndex++)
            {
                string name = $"param[{parameterIndex}]";
                census.Integer(name, (long)text.Parameters[parameterIndex]);
            }
        }

        census.Integer("node_count", tree._nodes.Count);
        foreach (KeyValuePair<uint, VignetteNode> entry in tree._nodes)
        {
            VignetteNode node = entry.Value;
            using CensusScope element = new(census, $"node 0x{entry.Key:x8}");
            census.Hex("nickname", node.Nickname.Id);
            census.Hex("id", node.Id);
            {
                List<uint> ids = node.Parents;
                using CensusScope list = new(census, "parent");
                census.Integer("count", ids.Count);
                for (int idIndex = 0; idIndex < ids.Count; idIndex++)
                {
                    string key = $"[{idIndex}]";
                    census.Hex(key, ids[idIndex]);
                }
            }
            {
                using CensusScope list = new(census, "child");
                census.Integer("count", node.Children.Count);
                for (int childIndex = 0; childIndex < node.Children.Count; childIndex++)
                {
                    string key = $"[{childIndex}]";
                    census.Hex(key, node.Children[childIndex]);
                }
            }
            census.Flag("implemented", node.Implemented);
            {
                using CensusScope list = new(census, "range");
                census.Integer("count", node.Ranges.Ranges.Count);
                int index = 0;
                foreach (VignetteRange range in node.Ranges.Ranges)
                {
                    using CensusScope item = new(census, $"[{index++}]");
                    census.Real("low", range.Low);
                    census.Real("high", range.High);
                }
            }

            VignetteNodeData data = node.Data;
            using CensusScope dataScope = new(census, "data");
            census.Real("weight", data.Weight);
            {
                using CensusScope list = new(census, "offer_text");
                census.Integer("count", data.OfferTexts.Count);
                for (int offerTextIndex = 0; offerTextIndex < data.OfferTexts.Count; offerTextIndex++)
                {
                    VignetteOfferText offer = data.OfferTexts[offerTextIndex];
                    using CensusScope item = new(census, $"[{offerTextIndex}]");
                    census.Flag("append", offer.AppendMode);
                    census.Integer("lines", offer.Lines.Count);
                    for (int lineIndex = 0; lineIndex < offer.Lines.Count; lineIndex++)
                    {
                        VignetteOfferLine line = offer.Lines[lineIndex];
                        using CensusScope lineScope = new(census, $"line[{lineIndex}]");
                        census.Integer("strid", line.StringId);
                        census.Integer("number", (int)line.GrammaticalNumber);
                        census.Integer("params", line.Parameters.Count);
                        for (int parameterIndex = 0; parameterIndex < line.Parameters.Count; parameterIndex++)
                        {
                            string key = $"param[{parameterIndex}]";
                            census.Integer(key, (long)line.Parameters[parameterIndex]);
                        }
                    }
                }
            }
            {
                using CensusScope list = new(census, "objective_text");
                census.Integer("count", data.ObjectiveTexts.Count);
                foreach (KeyValuePair<EncounterObjectiveKind, EncounterText> objective in data.ObjectiveTexts)
                {
                    string key = Invariant($"[{(int)objective.Key}]");
                    WriteText(key, objective.Value);
                }
            }
            WriteText("failure_text", data.FailureText);
            WriteText("reward_text", data.RewardText);
            census.Real("difficulty.low", data.Difficulty.Low);
            census.Real("difficulty.high", data.Difficulty.High);
            {
                using CensusScope list = new(census, "offer_group");
                census.Integer("count", data.OfferGroups.Count);
                for (int offerGroupIndex = 0; offerGroupIndex < data.OfferGroups.Count; offerGroupIndex++)
                {
                    string key = $"[{offerGroupIndex}]";
                    census.Hex(key, data.OfferGroups[offerGroupIndex].Value);
                }
            }
            {
                using CensusScope list = new(census, "hostile_group");
                census.Integer("count", data.HostileGroups.Count);
                for (int hostileGroupIndex = 0; hostileGroupIndex < data.HostileGroups.Count; hostileGroupIndex++)
                {
                    string key = $"[{hostileGroupIndex}]";
                    census.Hex(key, data.HostileGroups[hostileGroupIndex].Value);
                }
            }
            {
                using CensusScope list = new(census, "comm_sequence");
                census.Integer("count", data.CommSequence.Count);
                for (int commSequenceIndex = 0; commSequenceIndex < data.CommSequence.Count; commSequenceIndex++)
                {
                    VignetteCommLine comm = data.CommSequence[commSequenceIndex];
                    using CensusScope item = new(census, $"[{commSequenceIndex}]");
                    census.Integer("event", (long)comm.Event);
                    census.Integer("receiver", (long)comm.Audience);
                    census.Real("min_delay", comm.MinDelay);
                    census.Real("max_delay", comm.MaxDelay);
                    census.Integer("lines", comm.Lines.Count);
                    for (int lineIndex = 0; lineIndex < comm.Lines.Count; lineIndex++)
                    {
                        using CensusScope lineScope = new(census, $"line[{lineIndex}]");
                        census.Integer("id", (int)comm.Lines[lineIndex].Speaker);
                        census.Text("text", comm.Lines[lineIndex].Text);
                    }
                }
            }
            census.Hex("zone_types", (uint)data.ZoneTypes);
        }
    }

    public static void Write(CensusWriter census)
    {
        WriteVoicesSection(census);

        census.Section("content.empathy");
        Empathy.Census(census);

        WriteFormationSection(census);
        WritePilotSection(census);
        WriteNpcSection(census);
        WriteFactionSection(census);
        WriteShipClassSection(census);
        WriteLootSection(census);
        WriteScriptSection(census);
        WriteRankSection(census);

        census.Section("content.news");
        News.Census(census);

        WriteMissionBaseSection(census);
        WriteSystemSection(census);
        WriteVignetteSection(census);
    }

    private static void WriteIdList(CensusWriter census, string key, List<uint> ids)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", ids.Count);
        int index = 0;
        foreach (uint id in ids)
        {
            string name = $"[{index++}]";
            census.Hex(name, id);
        }
    }

    private static uint Bits(params global::System.ReadOnlySpan<bool> switches)
    {
        uint bits = 0;
        for (int bit = 0; bit < switches.Length; bit++)
        {
            bits |= switches[bit] ? 1u << bit : 0;
        }
        return bits;
    }

    private static void WriteDirectionWeights(CensusWriter census, string key, DirectionWeights weights)
    {
        WriteReals(census, key, [weights.Left, weights.Right, weights.Up, weights.Down], 4);
    }

    private static void WriteReals(CensusWriter census, string key, global::System.ReadOnlySpan<float> values, int count)
    {
        for (int valueIndex = 0; valueIndex < count; valueIndex++)
        {
            string name = $"{key}[{valueIndex}]";
            census.Real(name, values[valueIndex]);
        }
    }

    private static void WriteCostume(CensusWriter census, string key, in Costume costume)
    {
        using CensusScope scope = new(census, key);
        census.Hex("head", costume.Head);
        census.Hex("body", costume.Body);
        census.Hex("left_hand", costume.LeftHand);
        census.Hex("right_hand", costume.RightHand);
        census.Integer("accessories", costume.AccessoryCount);
        for (int accessoryIndex = 0; accessoryIndex < costume.AccessoryCount && accessoryIndex < Costume.MaxAccessories; accessoryIndex++)
        {
            string name = $"accessory[{accessoryIndex}]";
            census.Hex(name, costume.Accessories[accessoryIndex]);
        }
    }

    private static void WritePersonality(CensusWriter census, ShipAi.Personality personality)
    {
        {
            ShipAi.Personality.EvadeDodgeUse evadeDodge = personality.EvadeDodge;
            using CensusScope scope = new(census, "evade_dodge");
            census.Real("evade_activate_range", evadeDodge.EvadeActivateRange);
            WriteReals(census, "evade_dodge_style_weight", evadeDodge.EvadeDodgeStyleWeight, 4);
            census.Real("evade_dodge_cone_angle", evadeDodge.EvadeDodgeConeAngle);
            census.Real("evade_dodge_cone_angle_variance_percent", evadeDodge.EvadeDodgeConeAngleVariancePercent);
            census.Real("evade_dodge_waggle_axis_cone_angle", evadeDodge.EvadeDodgeWaggleAxisConeAngle);
            census.Real("evade_dodge_roll_angle", evadeDodge.EvadeDodgeRollAngle);
            census.Real("evade_dodge_interval_time", evadeDodge.EvadeDodgeIntervalTime);
            census.Real("evade_dodge_interval_time_variance_percent", evadeDodge.EvadeDodgeIntervalTimeVariancePercent);
            census.Real("evade_dodge_distance", evadeDodge.EvadeDodgeDistance);
            census.Real("evade_dodge_time", evadeDodge.EvadeDodgeTime);
            census.Real("evade_dodge_slide_throttle", evadeDodge.EvadeDodgeSlideThrottle);
            census.Real("evade_dodge_turn_throttle", evadeDodge.EvadeDodgeTurnThrottle);
            census.Real("evade_dodge_corkscrew_turn_throttle", evadeDodge.EvadeDodgeCorkscrewTurnThrottle);
            census.Real("evade_dodge_corkscrew_roll_throttle", evadeDodge.EvadeDodgeCorkscrewRollThrottle);
            census.Flag("evade_dodge_corkscrew_roll_flip_direction", evadeDodge.EvadeDodgeCorkscrewRollFlipDirection);
            WriteDirectionWeights(census, "evade_dodge_direction_weight", evadeDodge.EvadeDodgeDirectionWeight);
        }
        {
            ShipAi.Personality.EvadeBreakUse evadeBreak = personality.EvadeBreak;
            using CensusScope scope = new(census, "evade_break");
            census.Real("evade_break_time", evadeBreak.EvadeBreakTime);
            census.Real("evade_break_interval_time", evadeBreak.EvadeBreakIntervalTime);
            census.Real("evade_break_afterburner_delay", evadeBreak.EvadeBreakAfterburnerDelay);
            census.Real("evade_break_afterburner_delay_variance_percent", evadeBreak.EvadeBreakAfterburnerDelayVariancePercent);
            WriteDirectionWeights(census, "evade_break_direction_weight", evadeBreak.EvadeBreakDirectionWeight);
            census.Real("evade_break_roll_throttle", evadeBreak.EvadeBreakRollThrottle);
            census.Real("evade_break_turn_throttle", evadeBreak.EvadeBreakTurnThrottle);
            WriteReals(census, "evade_break_style_weight", evadeBreak.EvadeBreakStyleWeight, 3);
            census.Real("evade_break_attempt_reverse_time", evadeBreak.EvadeBreakAttemptReverseTime);
            census.Real("evade_break_reverse_distance", evadeBreak.EvadeBreakReverseDistance);
        }
        {
            ShipAi.Personality.BuzzHeadTowardUse buzzHeadToward = personality.BuzzHeadToward;
            using CensusScope scope = new(census, "buzz_head_toward");
            census.Real("buzz_max_time_to_head_away", buzzHeadToward.BuzzMaxTimeToHeadAway);
            WriteReals(census, "buzz_head_toward_style_weight", buzzHeadToward.BuzzHeadTowardStyleWeight, 3);
            census.Real("buzz_min_distance_to_head_toward", buzzHeadToward.BuzzMinDistanceToHeadToward);
            census.Real("buzz_min_distance_to_head_toward_variance_percent", buzzHeadToward.BuzzMinDistanceToHeadTowardVariancePercent);
            census.Real("buzz_head_toward_engine_throttle", buzzHeadToward.BuzzHeadTowardEngineThrottle);
            census.Real("buzz_head_toward_turn_throttle", buzzHeadToward.BuzzHeadTowardTurnThrottle);
            census.Real("buzz_head_toward_roll_throttle", buzzHeadToward.BuzzHeadTowardRollThrottle);
            census.Flag("buzz_head_toward_roll_flip_direction", buzzHeadToward.BuzzHeadTowardRollFlipDirection);
            WriteDirectionWeights(census, "buzz_dodge_direction_weight", buzzHeadToward.BuzzDodgeDirectionWeight);
            census.Real("buzz_dodge_turn_throttle", buzzHeadToward.BuzzDodgeTurnThrottle);
            census.Real("buzz_dodge_cone_angle", buzzHeadToward.BuzzDodgeConeAngle);
            census.Real("buzz_dodge_cone_angle_variance_percent", buzzHeadToward.BuzzDodgeConeAngleVariancePercent);
            census.Real("buzz_dodge_waggle_axis_cone_angle", buzzHeadToward.BuzzDodgeWaggleAxisConeAngle);
            census.Real("buzz_dodge_roll_angle", buzzHeadToward.BuzzDodgeRollAngle);
            census.Real("buzz_dodge_interval_time", buzzHeadToward.BuzzDodgeIntervalTime);
            census.Real("buzz_dodge_interval_time_variance_percent", buzzHeadToward.BuzzDodgeIntervalTimeVariancePercent);
            census.Real("buzz_slide_throttle", buzzHeadToward.BuzzSlideThrottle);
            census.Real("buzz_slide_interval_time", buzzHeadToward.BuzzSlideIntervalTime);
            census.Real("buzz_slide_interval_time_variance_percent", buzzHeadToward.BuzzSlideIntervalTimeVariancePercent);
        }
        {
            ShipAi.Personality.BuzzPassByUse buzzPassBy = personality.BuzzPassBy;
            using CensusScope scope = new(census, "buzz_pass_by");
            WriteReals(census, "buzz_pass_by_style_weight", buzzPassBy.BuzzPassByStyleWeight, 3);
            census.Real("buzz_distance_to_pass_by", buzzPassBy.BuzzDistanceToPassBy);
            census.Real("buzz_pass_by_time", buzzPassBy.BuzzPassByTime);
            census.Flag("buzz_drop_bomb_on_pass_by", buzzPassBy.BuzzDropBombOnPassBy);
            WriteDirectionWeights(census, "buzz_break_direction_weight", buzzPassBy.BuzzBreakDirectionWeight);
            census.Real("buzz_break_turn_throttle", buzzPassBy.BuzzBreakTurnThrottle);
            census.Real("buzz_pass_by_roll_throttle", buzzPassBy.BuzzPassByRollThrottle);
        }
        {
            ShipAi.Personality.TrailUse trail = personality.Trail;
            using CensusScope scope = new(census, "trail");
            census.Real("trail_lock_cone_angle", trail.TrailLockConeAngle);
            census.Real("trail_break_time", trail.TrailBreakTime);
            census.Real("trail_min_no_lock_time", trail.TrailMinNoLockTime);
            census.Real("trail_break_roll_throttle", trail.TrailBreakRollThrottle);
            census.Flag("trail_break_afterburner", trail.TrailBreakAfterburner);
            census.Real("trail_max_turn_throttle", trail.TrailMaxTurnThrottle);
            census.Real("trail_distance", trail.TrailDistance);
        }
        {
            ShipAi.Personality.StrafeUse strafe = personality.Strafe;
            using CensusScope scope = new(census, "strafe");
            census.Real("strafe_run_away_distance", strafe.StrafeRunAwayDistance);
            census.Real("strafe_attack_throttle", strafe.StrafeAttackThrottle);
            census.Real("strafe_turn_throttle", strafe.StrafeTurnThrottle);
        }
        {
            ShipAi.Personality.EngineKillUse engineKill = personality.EngineKill;
            using CensusScope scope = new(census, "engine_kill");
            census.Real("engine_kill_search_time", engineKill.EngineKillSearchTime);
            census.Real("engine_kill_face_time", engineKill.EngineKillFaceTime);
            census.Real("engine_kill_use_afterburner", engineKill.EngineKillUseAfterburner ? 1.0f : 0.0f);
            census.Real("engine_kill_afterburner_time", engineKill.EngineKillAfterburnerTime);
            census.Real("engine_kill_max_target_distance", engineKill.EngineKillMaxTargetDistance);
        }
        {
            ShipAi.Personality.RepairUse repair = personality.Repair;
            using CensusScope scope = new(census, "repair");
            census.Real("use_shield_repair_pre_delay", repair.UseShieldRepairPreDelay);
            census.Real("use_shield_repair_at_damage_percent", repair.UseShieldRepairAtDamagePercent);
            census.Real("use_shield_repair_post_delay", repair.UseShieldRepairPostDelay);
            census.Real("use_hull_repair_pre_delay", repair.UseHullRepairPreDelay);
            census.Real("use_hull_repair_at_damage_percent", repair.UseHullRepairAtDamagePercent);
            census.Real("use_hull_repair_post_delay", repair.UseHullRepairPostDelay);
        }
        {
            ShipAi.Personality.GunUse gun = personality.Gun;
            using CensusScope scope = new(census, "gun");
            census.Integer("fire_style", (long)gun.FireStyle);
            census.Real("gun_fire_interval_time", gun.GunFireIntervalTime);
            census.Real("gun_fire_interval_variance_percent", gun.GunFireIntervalVariancePercent);
            census.Real("gun_fire_burst_interval_time", gun.GunFireBurstIntervalTime);
            census.Real("gun_fire_burst_interval_variance_percent", gun.GunFireBurstIntervalVariancePercent);
            census.Real("gun_fire_no_burst_interval_time", gun.GunFireNoBurstIntervalTime);
            census.Real("gun_fire_accuracy_cone_angle", gun.GunFireAccuracyConeAngle);
            census.Real("gun_fire_accuracy_power", gun.GunFireAccuracyPower);
            census.Real("gun_fire_accuracy_power_npc", gun.GunFireAccuracyPowerNpc);
            census.Real("gun_range_threshold", gun.GunRangeThreshold);
            census.Real("gun_range_threshold_variance_percent", gun.GunRangeThresholdVariancePercent);
            census.Real("gun_target_point_switch_time", gun.GunTargetPointSwitchTime);
            census.Real("auto_turret_interval_time", gun.AutoTurretIntervalTime);
            census.Real("auto_turret_burst_interval_time", gun.AutoTurretBurstIntervalTime);
            census.Real("auto_turret_no_burst_interval_time", gun.AutoTurretNoBurstIntervalTime);
            census.Real("auto_turret_burst_interval_variance_percent", gun.AutoTurretBurstIntervalVariancePercent);
        }
        {
            ShipAi.Personality.MineUse mine = personality.Mine;
            using CensusScope scope = new(census, "mine");
            census.Real("mine_launch_cone_angle", mine.MineLaunchConeAngle);
            census.Real("mine_launch_range", mine.MineLaunchRange);
        }
        {
            ShipAi.Personality.MissileUse missile = personality.Missile;
            using CensusScope scope = new(census, "missile");
            census.Real("missile_launch_range", missile.MissileLaunchRange);
            census.Real("missile_launch_interval_time", missile.MissileLaunchIntervalTime);
            census.Real("missile_launch_interval_variance_percent", missile.MissileLaunchIntervalVariancePercent);
            census.Real("missile_launch_cone_angle", missile.MissileLaunchConeAngle);
            census.Real("anti_cruise_missile_min_distance", missile.AntiCruiseMissileMinDistance);
            census.Real("anti_cruise_missile_max_distance", missile.AntiCruiseMissileMaxDistance);
            census.Real("anti_cruise_missile_pre_fire_delay", missile.AntiCruiseMissilePreFireDelay);
            census.Real("anti_cruise_missile_interval_time", missile.AntiCruiseMissileIntervalTime);
        }
        {
            ShipAi.Personality.DamageReactionSettings damageReaction = personality.DamageReaction;
            using CensusScope scope = new(census, "damage_reaction");
            census.Real("evade_break_damage_trigger_percent", damageReaction.EvadeBreakDamageTriggerPercent);
            census.Real("evade_dodge_more_damage_trigger_percent", damageReaction.EvadeDodgeMoreDamageTriggerPercent);
            census.Real("drop_mines_damage_trigger_percent", damageReaction.DropMinesDamageTriggerPercent);
            census.Real("drop_mines_damage_trigger_time", damageReaction.DropMinesDamageTriggerTime);
            census.Real("engine_kill_face_damage_trigger_percent", damageReaction.EngineKillFaceDamageTriggerPercent);
            census.Real("engine_kill_face_damage_trigger_time", damageReaction.EngineKillFaceDamageTriggerTime);
            census.Real("roll_damage_trigger_percent", damageReaction.RollDamageTriggerPercent);
            census.Real("roll_damage_trigger_time", damageReaction.RollDamageTriggerTime);
            census.Real("afterburner_damage_trigger_percent", damageReaction.AfterburnerDamageTriggerPercent);
            census.Real("afterburner_damage_trigger_time", damageReaction.AfterburnerDamageTriggerTime);
            census.Real("brake_reverse_damage_trigger_percent", damageReaction.BrakeReverseDamageTriggerPercent);
            census.Real("fire_missiles_damage_trigger_percent", damageReaction.FireMissilesDamageTriggerPercent);
            census.Real("fire_missiles_damage_trigger_time", damageReaction.FireMissilesDamageTriggerTime);
            census.Real("fire_guns_damage_trigger_percent", damageReaction.FireGunsDamageTriggerPercent);
            census.Real("fire_guns_damage_trigger_time", damageReaction.FireGunsDamageTriggerTime);
        }
        {
            ShipAi.Personality.MissileReactionSettings missileReaction = personality.MissileReaction;
            using CensusScope scope = new(census, "missile_reaction");
            census.Real("evade_break_missile_reaction_time", missileReaction.EvadeBreakMissileReactionTime);
            census.Real("evade_slide_missile_reaction_time", missileReaction.EvadeSlideMissileReactionTime);
            census.Real("evade_afterburn_missile_reaction_time", missileReaction.EvadeAfterburnMissileReactionTime);
            census.Real("evade_missile_distance", missileReaction.EvadeMissileDistance);
        }
        {
            ShipAi.Personality.CountermeasureUse countermeasure = personality.Countermeasure;
            using CensusScope scope = new(census, "countermeasure");
            census.Real("countermeasure_active_time", countermeasure.CountermeasureActiveTime);
            census.Real("countermeasure_unactive_time", countermeasure.CountermeasureUnactiveTime);
        }
        {
            ShipAi.Personality.FormationUse formation = personality.Formation;
            using CensusScope scope = new(census, "formation");
            census.Real("force_attack_formation_active_time", formation.ForceAttackFormationActiveTime);
            census.Real("force_attack_formation_unactive_time", formation.ForceAttackFormationUnactiveTime);
            census.Real("break_formation_damage_trigger_percent", formation.BreakFormationDamageTriggerPercent);
            census.Real("break_formation_damage_trigger_time", formation.BreakFormationDamageTriggerTime);
            census.Real("break_apart_formation_damage_trigger_percent", formation.BreakApartFormationDamageTriggerPercent);
            census.Real("break_apart_formation_damage_trigger_time", formation.BreakApartFormationDamageTriggerTime);
            census.Real("break_formation_missile_reaction_time", formation.BreakFormationMissileReactionTime);
            census.Real("break_apart_formation_missile_reaction_time", formation.BreakApartFormationMissileReactionTime);
            census.Flag("break_apart_formation_on_buzz_head_toward", formation.BreakApartFormationOnBuzzHeadToward);
            census.Real("break_formation_on_buzz_head_toward_time", formation.BreakFormationOnBuzzHeadTowardTime);
            census.Flag("regroup_formation_on_buzz_head_toward", formation.RegroupFormationOnBuzzHeadToward);
            census.Flag("break_apart_formation_on_buzz_pass_by", formation.BreakApartFormationOnBuzzPassBy);
            census.Real("break_formation_on_buzz_pass_by_time", formation.BreakFormationOnBuzzPassByTime);
            census.Flag("regroup_formation_on_buzz_pass_by", formation.RegroupFormationOnBuzzPassBy);
            census.Flag("break_apart_formation_on_evade_dodge", formation.BreakApartFormationOnEvadeDodge);
            census.Real("break_formation_on_evade_dodge_time", formation.BreakFormationOnEvadeDodgeTime);
            census.Flag("regroup_formation_on_evade_dodge", formation.RegroupFormationOnEvadeDodge);
            census.Flag("break_apart_formation_on_evade_break", formation.BreakApartFormationOnEvadeBreak);
            census.Real("break_formation_on_evade_break_time", formation.BreakFormationOnEvadeBreakTime);
            census.Flag("regroup_formation_on_evade_break", formation.RegroupFormationOnEvadeBreak);
            census.Integer("formation_exit_mode", (long)formation.FormationExitMode);
            census.Real("formation_exit_top_turn_break_away_throttle", formation.FormationExitTopTurnBreakAwayThrottle);
            census.Real("formation_exit_roll_outrun_throttle", formation.FormationExitRollOutrunThrottle);
            census.Real("formation_exit_max_time", formation.FormationExitMaxTime);
            census.Flag("leader_makes_me_tougher", formation.LeaderMakesMeTougher);
        }
        {
            ShipAi.Personality.JobSettings job = personality.Job;
            using CensusScope scope = new(census, "job");
            census.Integer("range_threshold", job.RangeThreshold);
            census.Integer("scene_toughness_threshold", (long)job.SceneToughnessThreshold);
            census.Real("combat_drift_distance", job.CombatDriftDistance);
            for (int orderIndex = 0; orderIndex < ShipAi.Personality.JobSettings.AttackOrderCapacity; orderIndex++)
            {
                using CensusScope order = new(census, $"attack_order[{orderIndex}]");
                census.Integer("type", (long)job.AttackOrders[orderIndex].Type);
                if (job.AttackOrders[orderIndex].Type == AttackTarget.End)
                {
                    break;
                }
                census.Real("distance", job.AttackOrders[orderIndex].Distance);
                AttackWeapons weapons = job.AttackOrders[orderIndex].Weapons;
                census.Hex("weapons", Bits(weapons.Guns, weapons.Guided, weapons.Unguided, weapons.Torpedo));
            }
            for (int subtargetIndex = 0; subtargetIndex < ShipAi.Personality.JobSettings.SubtargetCapacity; subtargetIndex++)
            {
                string key = $"attack_subtarget_order[{subtargetIndex}]";
                census.Integer(key, (long)job.AttackSubtargetOrder[subtargetIndex]);
                if (job.AttackSubtargetOrder[subtargetIndex] == AttackSubtarget.End)
                {
                    break;
                }
            }
            census.Flag("wait_for_leader_target", job.WaitForLeaderTarget);
            census.Real("maximum_leader_target_distance", job.MaximumLeaderTargetDistance);
            census.Integer("field_targeting", (long)job.FieldTargeting);
            census.Hex("loot_preference", Bits(job.LootPreference.Commodities, job.LootPreference.Equipment, job.LootPreference.Potions));
            census.Integer("loot_flee_threshold", (long)job.LootFleeThreshold);
            census.Integer("wanted_good_count", job.WantedCargoCount);
            for (int goodIndex = 0; goodIndex < job.WantedCargoCount && goodIndex < ShipAi.Personality.JobSettings.WantedCargoCapacity; goodIndex++)
            {
                string key = $"wanted_good[{goodIndex}]";
                census.Hex(key, job.WantedCargo[goodIndex].Value);
            }
            census.Integer("flee_scene_threat_style", (long)job.FleeSceneThreatStyle);
            census.Real("flee_when_hull_damaged_percent", job.FleeWhenHullDamagedPercent);
            census.Flag("flee_when_leader_flees_style", job.FleeWhenLeaderFleesStyle);
            census.Flag("flee_no_weapons_style", job.FleeNoWeaponsStyle);
            census.Flag("allow_player_targeting", job.AllowPlayerTargeting);
            census.Real("scan_chance", job.ScanChance);
            census.Flag("force_attack_formation", job.ForceAttackFormation);
            census.Flag("force_attack_formation_used", job.ForceAttackFormationUsed);
        }
    }

    private static void WriteVoicesSection(CensusWriter census)
    {
        census.Section("content.voice");
        VoiceLines.Census(census);

        List<VoiceInfo> voices = VoiceProperties.Census();
        for (int voiceIndex = 0; voiceIndex < voices.Count; voiceIndex++)
        {
            using CensusScope scope = new(census, $"voice[{voiceIndex}]");
            census.Hex("voice", voices[voiceIndex].Voice);
            census.Hex("flags", (uint)voices[voiceIndex].Flags);
            census.Integer("lines", voices[voiceIndex].Lines.Count);
            foreach (var line in voices[voiceIndex].Lines)
            {
                string key = $"line 0x{line.Key:x8}";
                census.Integer(key, line.Value);
            }
        }
        using CensusScope voiceScope = new(census, "voice");
        census.Integer("count", voices.Count);
    }

    private static void WriteFormationSection(CensusWriter census)
    {
        census.Section("content.formation");
        SortedDictionary<uint, Formation> formations = Formation.Census();
        foreach ((uint id, Formation formation) in formations)
        {
            using CensusScope scope = new(census, $"formation 0x{id:x8}");
            census.Hex("id", formation.Id.Id);
            census.Vector("pos", formation.Position);
            census.Matrix("orient", formation.Orientation);
            census.Integer("positions", formation.Positions.Count);
            for (int positionIndex = 0; positionIndex < formation.Positions.Count; positionIndex++)
            {
                using CensusScope element = new(census, $"pos[{positionIndex}]");
                census.Vector("pos", formation.Positions[positionIndex].Position);
                census.Matrix("orient", formation.Positions[positionIndex].Orientation);
                census.Flag("player", formation.Positions[positionIndex].Player);
            }
        }
        using CensusScope formationScope = new(census, "formation");
        census.Integer("count", formations.Count);
    }

    private static void WritePilotSection(CensusWriter census)
    {
        census.Section("content.pilot");
        List<uint> ids = Pilots.CensusIds();
        foreach (uint id in ids)
        {
            ShipAi.Personality personality = new();

            using CensusScope scope = new(census, $"pilot 0x{id:x8}");
            bool loaded = Pilots.LoadPersonality(id, personality);
            census.Flag("loaded", loaded);
            WritePersonality(census, personality);
        }
        using CensusScope pilotScope = new(census, "pilot");
        census.Integer("count", ids.Count);
    }

    private static void WriteNpcSection(CensusWriter census)
    {
        census.Section("content.npc");
        foreach ((uint id, NpcShipArchetype archetype) in ContentModule.Current._npcShipArchetypes)
        {
            using CensusScope scope = new(census, $"npc_ship 0x{id:x8}");
            census.Hex("nickname", archetype.Nickname.Id);
            census.Hex("ship_archetype", archetype.ShipArchetype.Value);
            census.Hex("loadout", archetype.Loadout);
            census.Hex("pilot", archetype.Pilot.Id);
            census.Integer("state_graph", archetype.StateGraph);
            WriteIdList(census, "npc_class", archetype.NpcClass);
            census.Integer("level", archetype.Level);
        }
        {
            using CensusScope scope = new(census, "npc_ship");
            census.Integer("count", ContentModule.Current._npcShipArchetypes.Count);
        }

        foreach ((uint id, NpcCharacter npc) in ContentModule.Current._npcCharacters)
        {
            using CensusScope scope = new(census, $"npc_character 0x{id:x8}");
            WriteCostume(census, "costume", npc.Costume);
            census.Hex("voice", npc.Voice);
            census.Integer("individual_name", npc.IndividualName);
            census.Hex("affiliation", npc.Affiliation.Value);
            census.Hex("nickname", npc.Nickname.Id);
        }
        using CensusScope npcCharacterScope = new(census, "npc_character");
        census.Integer("count", ContentModule.Current._npcCharacters.Count);
    }

    private static void WriteNameRange(CensusWriter census, string key, NameRange range)
    {
        using CensusScope scope = new(census, key);
        census.Integer("count", range.Count);
        census.Integer("ranges", range.Ranges.Count);
        for (int rangeIndex = 0; rangeIndex < range.Ranges.Count; rangeIndex++)
        {
            using CensusScope element = new(census, $"[{rangeIndex}]");
            census.Integer("first", range.Ranges[rangeIndex].First);
            census.Integer("last", range.Ranges[rangeIndex].Last);
        }
    }

    private static void WriteFactionSection(CensusWriter census)
    {
        census.Section("content.faction");
        VectorSet<ReputationGroupId> groups = FactionProperties.GetGroups();
        foreach (ReputationGroupId group in groups)
        {
            using CensusScope scope = new(census, $"faction 0x{group:x8}");
            FactionProperties? properties = FactionProperties.Find(group);
            census.Flag("has_props", properties != null);
            if (properties != null)
            {
                using CensusScope propertiesScope = new(census, "props");
                census.Text("msg_id_prefix", properties.CommReferrableState.MessageIdPrefix);
                WriteIdList(census, "npc_ship", properties.NpcShips);
                census.Integer("jump_preference", (long)properties.JumpPreference);
                {
                    using CensusScope scan = new(census, "scan");
                    census.Integer("cargo", properties.Scan.Cargo.Count);
                    for (int cargoIndex = 0; cargoIndex < properties.Scan.Cargo.Count; cargoIndex++)
                    {
                        using CensusScope element = new(census, $"cargo[{cargoIndex}]");
                        census.Hex("archetype", properties.Scan.Cargo[cargoIndex].Archetype.Value);
                        census.Integer("level", properties.Scan.Cargo[cargoIndex].Level);
                    }
                    census.Real("chance", properties.Scan.Chance);
                    census.Flag("announce", properties.Scan.Announce);
                }
                WriteIdList(census, "good", properties.Goods.ConvertAll(good => good.Value));
                census.Integer("legality", (int)properties.Legality);
                census.Flag("singular", properties.Singular);
                {
                    using CensusScope formations = new(census, "formation");
                    census.Integer("count", properties.Formations.Count);
                    foreach (var formation in properties.Formations)
                    {
                        string key = $"0x{formation.Key:x8}";
                        census.Hex(key, formation.Value);
                    }
                }
                {
                    using CensusScope costumes = new(census, "space_costume");
                    census.Integer("count", properties.Costumes.Count);
                    for (int costumeIndex = 0; costumeIndex < properties.Costumes.Count; costumeIndex++)
                    {
                        string key = $"[{costumeIndex}]";
                        WriteCostume(census, key, properties.Costumes[costumeIndex]);
                    }
                }
                WriteIdList(census, "voice", properties.Voices);
                census.Integer("mc_costume", properties.McCostume);
            }

            FactionNames? names = FactionNames.Find(group);
            census.Flag("has_names", names != null);
            if (names != null)
            {
                using CensusScope namesScope = new(census, "names");
                census.Hex("group", names.Group.Value);
                WriteNameRange(census, "firstname_female", names.FemaleNames);
                WriteNameRange(census, "firstname_male", names.MaleNames);
                WriteNameRange(census, "lastname", names.LastNames);
                WriteNameRange(census, "formation_desig", names.FormationDesignations);
                WriteNameRange(census, "large_ship_names", names.LargeShipNames);
                census.Integer("large_ship_desig", names.LargeShipDesignation);
                census.Integer("short_name", names.ShortName);
                for (int rankIndex = 0; rankIndex < 3; rankIndex++)
                {
                    string key = $"rank_desig[{rankIndex}]";
                    census.Integer(key, names.RankDesignations[rankIndex]);
                }
                for (int textIndex = 0; textIndex < 8; textIndex++)
                {
                    string key = $"text[{textIndex}]";
                    census.Integer(key, names.Texts[textIndex]);
                }
                census.Integer("middle_rank", names.FirstMiddleRank);
                census.Integer("high_rank", names.FirstHighRank);
                census.Integer("large_ships_used", names.LargeShipsUsed.Count);
                census.Integer("names_used", names.NamesUsed.Count);
                census.Integer("formations_used", names.FormationsUsed.Count);
            }
        }
        using CensusScope factionScope = new(census, "faction");
        census.Integer("count", groups.Count);
    }

    private static void WriteShipClassSection(CensusWriter census)
    {
        census.Section("content.ship_class");
        SortedDictionary<uint, VectorSet<uint>> classes = ShipClasses.Census();
        foreach ((uint id, VectorSet<uint> members) in classes)
        {
            WriteIdList(census, $"ship_class 0x{id:x8}", members);
        }
        {
            using CensusScope scope = new(census, "ship_class");
            census.Integer("count", classes.Count);
        }

        SortedDictionary<ArchetypeId, List<uint>> properties = ShipClasses.CensusProperties();
        foreach ((ArchetypeId archetype, List<uint> propertiesOf) in properties)
        {
            WriteIdList(census, $"ship_property 0x{archetype:x8}", propertiesOf);
        }
        using CensusScope shipPropertyScope = new(census, "ship_property");
        census.Integer("count", properties.Count);
    }

    private static void WriteLootSection(CensusWriter census)
    {
        census.Section("content.loot");
        for (int lootPropertyIndex = 0; lootPropertyIndex < ContentModule.Current._lootProperties.Count; lootPropertyIndex++)
        {
            LootProperties loot = ContentModule.Current._lootProperties[lootPropertyIndex];
            using CensusScope scope = new(census, $"loot_props[{lootPropertyIndex}]");
            census.Hex("nickname", loot.Nickname.Value);
            census.Real("drop_chance", loot.DropChance);
            census.Integer("min_worth", loot.MinWorth);
            census.Integer("worth_mult", loot.WorthMultiplier);
            census.Integer("min_drop", loot.MinDrop);
            census.Integer("max_drop", loot.MaxDrop);
            census.Integer("max_drop_large", loot.MaxDropLarge);
        }
        {
            using CensusScope scope = new(census, "loot_props");
            census.Integer("count", ContentModule.Current._lootProperties.Count);
        }
        for (int phantomLootIndex = 0; phantomLootIndex < ContentModule.Current._phantomLoot.Count; phantomLootIndex++)
        {
            PhantomLoot loot = ContentModule.Current._phantomLoot[phantomLootIndex];
            using CensusScope scope = new(census, $"phantom_loot[{phantomLootIndex}]");
            census.Hex("nickname", loot.Nickname.Id);
            census.Integer("min_toughness", loot.MinToughness);
            census.Integer("max_toughness", loot.MaxToughness);
            census.Real("chance", loot.Chance);
            census.Integer("min_drop", loot.MinDrop);
            census.Integer("max_drop", loot.MaxDrop);
        }
        using CensusScope phantomLootScope = new(census, "phantom_loot");
        census.Integer("count", ContentModule.Current._phantomLoot.Count);
    }

    private static void WriteScriptSection(CensusWriter census)
    {
        census.Section("content.generic_script");
        for (int segment = 0; segment < (int)ScriptSegment.Count; segment++)
        {
            for (int gender = 0; gender < GenericScripts.GenderCount; gender++)
            {
                for (int posture = 0; posture < GenericScripts.PostureCount; posture++)
                {
                    List<string> scripts = GenericScripts.Census(segment, gender, posture);
                    using CensusScope scope = new(census, $"generic_script[{segment}][{gender}][{posture}]");
                    census.Integer("count", scripts.Count);
                    for (int scriptIndex = 0; scriptIndex < scripts.Count; scriptIndex++)
                    {
                        string key = $"[{scriptIndex}]";
                        census.Text(key, scripts[scriptIndex]);
                    }
                }
            }
        }

        SortedDictionary<uint, List<string>> exclusions = GenericScripts.CensusGcsExclusions();
        foreach ((uint voice, List<string> scripts) in exclusions)
        {
            using CensusScope scope = new(census, $"gcs_exclusion 0x{voice:x8}");
            census.Integer("count", scripts.Count);
            for (int scriptIndex = 0; scriptIndex < scripts.Count; scriptIndex++)
            {
                string key = $"[{scriptIndex}]";
                census.Text(key, scripts[scriptIndex]);
            }
        }
        using CensusScope gcsExclusionScope = new(census, "gcs_exclusion");
        census.Integer("count", exclusions.Count);
    }

    private static void WriteRankSection(CensusWriter census)
    {
        census.Section("content.rank");
        List<ToughnessPoint> scale = ContentPlayerStats.CensusToughnessScale();
        {
            using CensusScope scope = new(census, "toughness_scale");
            census.Integer("count", scale.Count);
            for (int scaleIndex = 0; scaleIndex < scale.Count; scaleIndex++)
            {
                using CensusScope element = new(census, $"[{scaleIndex}]");
                census.Integer("worth", scale[scaleIndex].Worth);
                census.Integer("rank", scale[scaleIndex].Rank);
            }
        }

        List<RankDifficulty> difficulties = MissionDifficulty.CensusRankDifficulties();
        using CensusScope rankDifficultyScope = new(census, "rank_difficulty");
        census.Integer("count", difficulties.Count);
        for (int difficultyIndex = 0; difficultyIndex < difficulties.Count; difficultyIndex++)
        {
            using CensusScope element = new(census, $"[{difficultyIndex}]");
            census.Integer("state", (int)difficulties[difficultyIndex].StoryState);
            census.Real("difficulty", difficulties[difficultyIndex].Difficulty);
        }
    }

    private static void WriteMissionBaseSection(CensusWriter census)
    {
        census.Section("content.mbase");
        int count = 0;
        for (Universe.Base? universeBase = Universe.GetFirstBase(); universeBase != null; universeBase = Universe.GetNextBase())
        {
            BaseInfo? @base = BaseInfo.Find(universeBase.GetId());
            if (@base == null)
            {
                continue;
            }
            count++;
            using CensusScope scope = new(census, $"mbase 0x{universeBase.GetId():x8}");
            census.Hex("base", @base.Base.Value);
            census.Text("msg_id_prefix", @base.CommReferrableState.MessageIdPrefix);
            census.Integer("users", @base.LoadCount);
            census.Hex("local_faction", @base.LocalFaction.Value);
            census.Integer("min_offers", @base.Offers.MinOffers);
            census.Integer("max_offers", @base.Offers.MaxOffers);
            census.Integer("rooms", @base.Rooms.Count);
            census.Integer("npcs", @base.Npcs.Count);
            census.Integer("mrooms", @base.MissionRooms.Count);

            using CensusScope factions = new(census, "faction");
            census.Integer("count", @base.Factions.Count);
            for (int factionIndex = 0; factionIndex < @base.Factions.Count; factionIndex++)
            {
                BaseFaction faction = @base.Factions[factionIndex].value;
                using CensusScope element = new(census, $"[{factionIndex}]");
                census.Real("weight", @base.Factions[factionIndex].weight);
                census.Hex("faction", faction.Faction.Value);
                WriteIdList(census, "npc", faction.Npcs);
                census.Integer("missions", faction.Missions.Count);
                for (int missionIndex = 0; missionIndex < faction.Missions.Count; missionIndex++)
                {
                    using CensusScope mission = new(census, $"mission[{missionIndex}]");
                    census.Real("weight", faction.Missions[missionIndex].weight);
                    census.Real("min_difficulty", faction.Missions[missionIndex].value.MinDifficulty);
                    census.Real("max_difficulty", faction.Missions[missionIndex].value.MaxDifficulty);
                    census.Text("type", faction.Missions[missionIndex].value.Type);
                }
            }
        }
        using CensusScope missionBaseScope = new(census, "mbase");
        census.Integer("count", count);
    }

    private static readonly ImmutableArray<string> s_pathTableKeys = ["shortest_path", "legal_path", "illegal_path"];

    private static void WriteSystemSection(CensusWriter census)
    {
        census.Section("content.system");
        WriteIdList(census, "system_info", SystemInfo.GetAll().Keys.Select(system => system.Value).ToList());

        WriteIdList(census, "npc_locked_gate", ContentModule.Current._npcLockedGates.ConvertAll(gate => gate.Value));
        {
            using CensusScope scope = new(census, "locked_gate");
            census.Integer("count", ContentModule.Current._lockedGates.Count);
            for (int lockedGateIndex = 0; lockedGateIndex < ContentModule.Current._lockedGates.Count; lockedGateIndex++)
            {
                using CensusScope element = new(census, $"[{lockedGateIndex}]");
                census.Hex("gate", ContentModule.Current._lockedGates[lockedGateIndex].Gate.Value);
                WriteIdList(census, "client", ContentModule.Current._lockedGates[lockedGateIndex].Clients.ConvertAll(client => client.Value));
            }
        }

        for (int tableType = 0; tableType < 3; tableType++)
        {
            SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>>? table = SystemPaths.GetTable((ConnectionType)tableType);
            using CensusScope scope = new(census, s_pathTableKeys[tableType]);
            census.Integer("count", table != null ? (long)table.Count : -1);
            if (table == null)
            {
                continue;
            }
            foreach (KeyValuePair<SystemId, SortedDictionary<SystemId, List<SystemId>>> fromSystem in table)
            {
                foreach (KeyValuePair<SystemId, List<SystemId>> toSystem in fromSystem.Value)
                {
                    string path = "";
                    foreach (SystemId system in toSystem.Value)
                    {
                        path += path.Length == 0 ? $"{system:x8}" : $" {system:x8}";
                    }
                    string key = $"0x{fromSystem.Key:x8} 0x{toSystem.Key:x8}";
                    census.Text(key, path);
                }
            }
        }
    }

    private static void WriteVignetteSection(CensusWriter census)
    {
        census.Section("content.vignette");
        {
            using CensusScope scope = new(census, "money");
            census.Integer("count", ContentModule.Current._difficultyMoney.Count);
            int index = 0;
            foreach (KeyValuePair<float, int> entry in ContentModule.Current._difficultyMoney)
            {
                using CensusScope element = new(census, $"[{index++}]");
                census.Real("difficulty", entry.Key);
                census.Integer("money", entry.Value);
            }
        }
        {
            using CensusScope scope = new(census, "rank_difficulty");
            census.Integer("count", ContentModule.Current._rankDifficulty.Count);
            foreach (KeyValuePair<int, List<float>> entry in ContentModule.Current._rankDifficulty)
            {
                using CensusScope element = new(census, Invariant($"rank {entry.Key}"));
                census.Integer("count", entry.Value.Count);
                for (int valueIndex = 0; valueIndex < entry.Value.Count; valueIndex++)
                {
                    string key = $"[{valueIndex}]";
                    census.Real(key, entry.Value[valueIndex]);
                }
            }
        }

        census.Real("bonus_loot.chance", BonusLoot.GetChance());
        SortedDictionary<ReputationGroupId, List<(BonusLoot loot, float weight)>> bonus = BonusLoot.Census();
        foreach ((ReputationGroupId group, List<(BonusLoot loot, float weight)> groupLoots) in bonus)
        {
            using CensusScope scope = new(census, $"bonus_loot 0x{group:x8}");
            census.Integer("count", groupLoots.Count);
            for (int groupLootIndex = 0; groupLootIndex < groupLoots.Count; groupLootIndex++)
            {
                BonusLoot loot = groupLoots[groupLootIndex].loot;
                using CensusScope element = new(census, $"[{groupLootIndex}]");
                census.Real("weight", groupLoots[groupLootIndex].weight);
                census.Hex("archetype", loot.Archetype.Value);
                census.Integer("min_count", loot.MinCount);
                census.Integer("max_count", loot.MaxCount);
                census.Real("min_difficulty", loot.MinDifficulty);
                census.Real("max_difficulty", loot.MaxDifficulty);
            }
        }
        {
            using CensusScope scope = new(census, "bonus_loot");
            census.Integer("count", bonus.Count);
        }

        SortedDictionary<uint, SolarFormation> formations = SolarFormation.GetAll();
        foreach ((uint id, SolarFormation formation) in formations)
        {
            using CensusScope scope = new(census, $"solar_formation 0x{id:x8}");
            census.Hex("nickname", formation.Nickname.Id);
            census.Integer("type", (long)formation.Type);
            census.Integer("entries", formation.Entries.Count);
            for (int entryIndex = 0; entryIndex < formation.Entries.Count; entryIndex++)
            {
                SolarFormationEntry item = formation.Entries[entryIndex];
                using CensusScope element = new(census, $"entry[{entryIndex}]");
                census.Flag("required", item.Required);
                census.Vector("pos", item.Transform.Translation);

                census.Matrix("orient", item.Transform.Orientation);
                census.Integer("kind", (long)item.Kind);
            }
        }
        {
            using CensusScope scope = new(census, "solar_formation");
            census.Integer("count", formations.Count);
        }

        SortedDictionary<uint, KillableSolar> solars = KillableSolar.Census();
        foreach ((uint id, KillableSolar solar) in solars)
        {
            using CensusScope scope = new(census, $"killable_solar 0x{id:x8}");
            census.Hex("nickname", solar.Nickname.Id);
            census.Integer("kind", (long)solar.Kind);
            census.Integer("string_id", solar.DescriptionIndex);
            census.Flag("all_factions", solar.AllFactions);
            WriteIdList(census, "faction", solar.Factions.ConvertAll(faction => faction.Value));
            census.Hex("archetype", solar.Archetype.Value);
            census.Hex("loadout", solar.Loadout);
            census.Real("min_hit_points", solar.MinHitPoints);
            census.Real("max_hit_points", solar.MaxHitPoints);
            census.Real("min_difficulty", solar.MinDifficulty);
            census.Real("max_difficulty", solar.MaxDifficulty);
            census.Hex("zone_types", (uint)solar.ZoneTypes);
            census.Integer("pilot_choices", solar.PilotChoices);
        }
        {
            using CensusScope scope = new(census, "killable_solar");
            census.Integer("count", solars.Count);
        }

        List<VignetteCriticalLoot> loots = CriticalLoot.Census();
        for (int lootIndex = 0; lootIndex < loots.Count; lootIndex++)
        {
            VignetteCriticalLoot loot = loots[lootIndex];
            using CensusScope scope = new(census, $"critical_loot[{lootIndex}]");
            census.Integer("name", loot.DescriptionIndex);
            census.Hex("archetype", loot.Archetype.Value);
            WriteIdList(census, "type", loot.Goals.ConvertAll(goal => (uint)goal));
            census.Flag("all_factions", loot.AllFactions);
            WriteIdList(census, "faction", loot.Factions.ConvertAll(faction => faction.Value));
        }
        {
            using CensusScope scope = new(census, "critical_loot");
            census.Integer("count", loots.Count);
        }

        WriteVignetteTree(census);
    }
}
