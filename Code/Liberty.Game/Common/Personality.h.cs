
namespace Liberty.Game.Common
{
}

namespace Liberty.Game.Server
{
    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality : IClone<Personality>
            {
                public enum TOUGHNESS_TYPE
                {
                    EASIEST = 0,
                    EASY = 1,
                    EQUAL = 2,
                    HARD = 3,
                    HARDEST = 4,
                }

                public partial class BuzzHeadTowardUseStruct
                {
                    public float buzz_max_time_to_head_away;
                    public float[] buzz_head_toward_style_weight = new float[3];
                    public float buzz_min_distance_to_head_toward;
                    public float buzz_min_distance_to_head_toward_variance_percent;
                    public float buzz_head_toward_engine_throttle;
                    public float buzz_head_toward_turn_throttle;
                    public float buzz_head_toward_roll_throttle;
                    public bool buzz_head_toward_roll_flip_direction;
                    public float[] buzz_dodge_direction_weight = new float[4];
                    public float buzz_dodge_turn_throttle;
                    public float buzz_dodge_cone_angle;
                    public float buzz_dodge_cone_angle_variance_percent;
                    public float buzz_dodge_waggle_axis_cone_angle;
                    public float buzz_dodge_roll_angle;
                    public float buzz_dodge_interval_time;
                    public float buzz_dodge_interval_time_variance_percent;
                    public float buzz_slide_throttle;
                    public float buzz_slide_interval_time;
                    public float buzz_slide_interval_time_variance_percent;

                    public void CopyFrom(BuzzHeadTowardUseStruct other)
                    {
                        buzz_max_time_to_head_away = other.buzz_max_time_to_head_away;
                        global::System.Array.Copy(other.buzz_head_toward_style_weight, buzz_head_toward_style_weight, 3);
                        buzz_min_distance_to_head_toward = other.buzz_min_distance_to_head_toward;
                        buzz_min_distance_to_head_toward_variance_percent = other.buzz_min_distance_to_head_toward_variance_percent;
                        buzz_head_toward_engine_throttle = other.buzz_head_toward_engine_throttle;
                        buzz_head_toward_turn_throttle = other.buzz_head_toward_turn_throttle;
                        buzz_head_toward_roll_throttle = other.buzz_head_toward_roll_throttle;
                        buzz_head_toward_roll_flip_direction = other.buzz_head_toward_roll_flip_direction;
                        global::System.Array.Copy(other.buzz_dodge_direction_weight, buzz_dodge_direction_weight, 4);
                        buzz_dodge_turn_throttle = other.buzz_dodge_turn_throttle;
                        buzz_dodge_cone_angle = other.buzz_dodge_cone_angle;
                        buzz_dodge_cone_angle_variance_percent = other.buzz_dodge_cone_angle_variance_percent;
                        buzz_dodge_waggle_axis_cone_angle = other.buzz_dodge_waggle_axis_cone_angle;
                        buzz_dodge_roll_angle = other.buzz_dodge_roll_angle;
                        buzz_dodge_interval_time = other.buzz_dodge_interval_time;
                        buzz_dodge_interval_time_variance_percent = other.buzz_dodge_interval_time_variance_percent;
                        buzz_slide_throttle = other.buzz_slide_throttle;
                        buzz_slide_interval_time = other.buzz_slide_interval_time;
                        buzz_slide_interval_time_variance_percent = other.buzz_slide_interval_time_variance_percent;
                    }
                }

                public partial class BuzzPassByUseStruct
                {
                    public float[] buzz_pass_by_style_weight = new float[3];
                    public float buzz_distance_to_pass_by;
                    public float buzz_pass_by_time;
                    public bool buzz_drop_bomb_on_pass_by;
                    public float[] buzz_break_direction_weight = new float[4];
                    public float buzz_break_direction_cone_angle;
                    public float buzz_break_turn_throttle;
                    public float buzz_pass_by_roll_throttle;

                    public void CopyFrom(BuzzPassByUseStruct other)
                    {
                        global::System.Array.Copy(other.buzz_pass_by_style_weight, buzz_pass_by_style_weight, 3);
                        buzz_distance_to_pass_by = other.buzz_distance_to_pass_by;
                        buzz_pass_by_time = other.buzz_pass_by_time;
                        buzz_drop_bomb_on_pass_by = other.buzz_drop_bomb_on_pass_by;
                        global::System.Array.Copy(other.buzz_break_direction_weight, buzz_break_direction_weight, 4);
                        buzz_break_direction_cone_angle = other.buzz_break_direction_cone_angle;
                        buzz_break_turn_throttle = other.buzz_break_turn_throttle;
                        buzz_pass_by_roll_throttle = other.buzz_pass_by_roll_throttle;
                    }
                }

                public partial class CountermeasureUseStruct
                {
                    public float countermeasure_active_time;
                    public float countermeasure_unactive_time;

                    public void CopyFrom(CountermeasureUseStruct other)
                    {
                        countermeasure_active_time = other.countermeasure_active_time;
                        countermeasure_unactive_time = other.countermeasure_unactive_time;
                    }
                }

                public partial class DamageReactionStruct
                {
                    public float evade_break_damage_trigger_percent;
                    public float evade_dodge_more_damage_trigger_percent;
                    public float drop_mines_damage_trigger_percent;
                    public float drop_mines_damage_trigger_time;
                    public float engine_kill_face_damage_trigger_percent;
                    public float engine_kill_face_damage_trigger_time;
                    public float roll_damage_trigger_percent;
                    public float roll_damage_trigger_time;
                    public float afterburner_damage_trigger_percent;
                    public float afterburner_damage_trigger_time;
                    public float brake_reverse_damage_trigger_percent;
                    public float fire_missiles_damage_trigger_percent;
                    public float fire_missiles_damage_trigger_time;
                    public float fire_guns_damage_trigger_percent;
                    public float fire_guns_damage_trigger_time;
                    public uint unknown3C;
                    public uint unknown40;

                    public void CopyFrom(DamageReactionStruct other)
                    {
                        evade_break_damage_trigger_percent = other.evade_break_damage_trigger_percent;
                        evade_dodge_more_damage_trigger_percent = other.evade_dodge_more_damage_trigger_percent;
                        drop_mines_damage_trigger_percent = other.drop_mines_damage_trigger_percent;
                        drop_mines_damage_trigger_time = other.drop_mines_damage_trigger_time;
                        engine_kill_face_damage_trigger_percent = other.engine_kill_face_damage_trigger_percent;
                        engine_kill_face_damage_trigger_time = other.engine_kill_face_damage_trigger_time;
                        roll_damage_trigger_percent = other.roll_damage_trigger_percent;
                        roll_damage_trigger_time = other.roll_damage_trigger_time;
                        afterburner_damage_trigger_percent = other.afterburner_damage_trigger_percent;
                        afterburner_damage_trigger_time = other.afterburner_damage_trigger_time;
                        brake_reverse_damage_trigger_percent = other.brake_reverse_damage_trigger_percent;
                        fire_missiles_damage_trigger_percent = other.fire_missiles_damage_trigger_percent;
                        fire_missiles_damage_trigger_time = other.fire_missiles_damage_trigger_time;
                        fire_guns_damage_trigger_percent = other.fire_guns_damage_trigger_percent;
                        fire_guns_damage_trigger_time = other.fire_guns_damage_trigger_time;
                        unknown3C = other.unknown3C;
                        unknown40 = other.unknown40;
                    }
                }

                public partial class EngineKillUseStruct
                {
                    public float engine_kill_search_time;
                    public float engine_kill_face_time;
                    public float engine_kill_use_afterburner;
                    public float engine_kill_afterburner_time;
                    public float engine_kill_max_target_distance;

                    public void CopyFrom(EngineKillUseStruct other)
                    {
                        engine_kill_search_time = other.engine_kill_search_time;
                        engine_kill_face_time = other.engine_kill_face_time;
                        engine_kill_use_afterburner = other.engine_kill_use_afterburner;
                        engine_kill_afterburner_time = other.engine_kill_afterburner_time;
                        engine_kill_max_target_distance = other.engine_kill_max_target_distance;
                    }
                }

                public partial class EvadeBreakUseStruct
                {
                    public float evade_break_time;
                    public float evade_break_interval_time;
                    public float evade_break_afterburner_delay;
                    public float evade_break_afterburner_delay_variance_percent;
                    public float[] evade_break_direction_weight = new float[4];
                    public float evade_break_roll_throttle;
                    public float evade_break_turn_throttle;
                    public float[] evade_break_style_weight = new float[3];
                    public float evade_break_attempt_reverse_time;
                    public float evade_break_reverse_distance;

                    public void CopyFrom(EvadeBreakUseStruct other)
                    {
                        evade_break_time = other.evade_break_time;
                        evade_break_interval_time = other.evade_break_interval_time;
                        evade_break_afterburner_delay = other.evade_break_afterburner_delay;
                        evade_break_afterburner_delay_variance_percent = other.evade_break_afterburner_delay_variance_percent;
                        global::System.Array.Copy(other.evade_break_direction_weight, evade_break_direction_weight, 4);
                        evade_break_roll_throttle = other.evade_break_roll_throttle;
                        evade_break_turn_throttle = other.evade_break_turn_throttle;
                        global::System.Array.Copy(other.evade_break_style_weight, evade_break_style_weight, 3);
                        evade_break_attempt_reverse_time = other.evade_break_attempt_reverse_time;
                        evade_break_reverse_distance = other.evade_break_reverse_distance;
                    }
                }

                public partial class EvadeDodgeUseStruct
                {
                    public float evade_activate_range;
                    public float[] evade_dodge_style_weight = new float[4];
                    public float evade_dodge_cone_angle;
                    public float evade_dodge_cone_angle_variance_percent;
                    public float evade_dodge_waggle_axis_cone_angle;
                    public float evade_dodge_roll_angle;
                    public float evade_dodge_interval_time;
                    public float evade_dodge_interval_time_variance_percent;
                    public float evade_dodge_distance;
                    public float evade_dodge_time;
                    public float evade_dodge_slide_throttle;
                    public float evade_dodge_turn_throttle;
                    public float evade_dodge_corkscrew_turn_throttle;
                    public float evade_dodge_corkscrew_roll_throttle;
                    public bool evade_dodge_corkscrew_roll_flip_direction;
                    public float[] evade_dodge_direction_weight = new float[4];

                    public void CopyFrom(EvadeDodgeUseStruct other)
                    {
                        evade_activate_range = other.evade_activate_range;
                        global::System.Array.Copy(other.evade_dodge_style_weight, evade_dodge_style_weight, 4);
                        evade_dodge_cone_angle = other.evade_dodge_cone_angle;
                        evade_dodge_cone_angle_variance_percent = other.evade_dodge_cone_angle_variance_percent;
                        evade_dodge_waggle_axis_cone_angle = other.evade_dodge_waggle_axis_cone_angle;
                        evade_dodge_roll_angle = other.evade_dodge_roll_angle;
                        evade_dodge_interval_time = other.evade_dodge_interval_time;
                        evade_dodge_interval_time_variance_percent = other.evade_dodge_interval_time_variance_percent;
                        evade_dodge_distance = other.evade_dodge_distance;
                        evade_dodge_time = other.evade_dodge_time;
                        evade_dodge_slide_throttle = other.evade_dodge_slide_throttle;
                        evade_dodge_turn_throttle = other.evade_dodge_turn_throttle;
                        evade_dodge_corkscrew_turn_throttle = other.evade_dodge_corkscrew_turn_throttle;
                        evade_dodge_corkscrew_roll_throttle = other.evade_dodge_corkscrew_roll_throttle;
                        evade_dodge_corkscrew_roll_flip_direction = other.evade_dodge_corkscrew_roll_flip_direction;
                        global::System.Array.Copy(other.evade_dodge_direction_weight, evade_dodge_direction_weight, 4);
                    }
                }

                public partial class FormationUseStruct
                {
                    public float force_attack_formation_active_time;
                    public float force_attack_formation_unactive_time;
                    public float break_formation_damage_trigger_percent;
                    public float break_formation_damage_trigger_time;
                    public float break_apart_formation_damage_trigger_percent;
                    public float break_apart_formation_damage_trigger_time;
                    public float break_formation_missile_reaction_time;
                    public float break_apart_formation_missile_reaction_time;
                    public bool break_apart_formation_on_buzz_head_toward;
                    public float break_formation_on_buzz_head_toward_time;
                    public bool regroup_formation_on_buzz_head_toward;
                    public bool break_apart_formation_on_buzz_pass_by;
                    public float break_formation_on_buzz_pass_by_time;
                    public bool regroup_formation_on_buzz_pass_by;
                    public bool break_apart_formation_on_evade_dodge;
                    public float break_formation_on_evade_dodge_time;
                    public bool regroup_formation_on_evade_dodge;
                    public bool break_apart_formation_on_evade_break;
                    public float break_formation_on_evade_break_time;
                    public bool regroup_formation_on_evade_break;
                    public int formation_exit_mode;
                    public float formation_exit_top_turn_break_away_throttle;
                    public float formation_exit_roll_outrun_throttle;
                    public float formation_exit_max_time;
                    public bool leader_makes_me_tougher;

                    public void CopyFrom(FormationUseStruct other)
                    {
                        force_attack_formation_active_time = other.force_attack_formation_active_time;
                        force_attack_formation_unactive_time = other.force_attack_formation_unactive_time;
                        break_formation_damage_trigger_percent = other.break_formation_damage_trigger_percent;
                        break_formation_damage_trigger_time = other.break_formation_damage_trigger_time;
                        break_apart_formation_damage_trigger_percent = other.break_apart_formation_damage_trigger_percent;
                        break_apart_formation_damage_trigger_time = other.break_apart_formation_damage_trigger_time;
                        break_formation_missile_reaction_time = other.break_formation_missile_reaction_time;
                        break_apart_formation_missile_reaction_time = other.break_apart_formation_missile_reaction_time;
                        break_apart_formation_on_buzz_head_toward = other.break_apart_formation_on_buzz_head_toward;
                        break_formation_on_buzz_head_toward_time = other.break_formation_on_buzz_head_toward_time;
                        regroup_formation_on_buzz_head_toward = other.regroup_formation_on_buzz_head_toward;
                        break_apart_formation_on_buzz_pass_by = other.break_apart_formation_on_buzz_pass_by;
                        break_formation_on_buzz_pass_by_time = other.break_formation_on_buzz_pass_by_time;
                        regroup_formation_on_buzz_pass_by = other.regroup_formation_on_buzz_pass_by;
                        break_apart_formation_on_evade_dodge = other.break_apart_formation_on_evade_dodge;
                        break_formation_on_evade_dodge_time = other.break_formation_on_evade_dodge_time;
                        regroup_formation_on_evade_dodge = other.regroup_formation_on_evade_dodge;
                        break_apart_formation_on_evade_break = other.break_apart_formation_on_evade_break;
                        break_formation_on_evade_break_time = other.break_formation_on_evade_break_time;
                        regroup_formation_on_evade_break = other.regroup_formation_on_evade_break;
                        formation_exit_mode = other.formation_exit_mode;
                        formation_exit_top_turn_break_away_throttle = other.formation_exit_top_turn_break_away_throttle;
                        formation_exit_roll_outrun_throttle = other.formation_exit_roll_outrun_throttle;
                        formation_exit_max_time = other.formation_exit_max_time;
                        leader_makes_me_tougher = other.leader_makes_me_tougher;
                    }
                }

                public partial class GunUseStruct
                {
                    public int fire_style;
                    public float gun_fire_interval_time;
                    public float gun_fire_interval_variance_percent;
                    public float gun_fire_burst_interval_time;
                    public float gun_fire_burst_interval_variance_percent;
                    public float gun_fire_no_burst_interval_time;
                    public float gun_fire_accuracy_cone_angle;
                    public float gun_fire_accuracy_power;
                    public float gun_fire_accuracy_power_npc;
                    public float gun_range_threshold;
                    public float gun_range_threshold_variance_percent;
                    public float gun_target_point_switch_time;
                    public float auto_turret_interval_time;
                    public float auto_turret_burst_interval_time;
                    public float auto_turret_no_burst_interval_time;
                    public float auto_turret_burst_interval_variance_percent;

                    public void CopyFrom(GunUseStruct other)
                    {
                        fire_style = other.fire_style;
                        gun_fire_interval_time = other.gun_fire_interval_time;
                        gun_fire_interval_variance_percent = other.gun_fire_interval_variance_percent;
                        gun_fire_burst_interval_time = other.gun_fire_burst_interval_time;
                        gun_fire_burst_interval_variance_percent = other.gun_fire_burst_interval_variance_percent;
                        gun_fire_no_burst_interval_time = other.gun_fire_no_burst_interval_time;
                        gun_fire_accuracy_cone_angle = other.gun_fire_accuracy_cone_angle;
                        gun_fire_accuracy_power = other.gun_fire_accuracy_power;
                        gun_fire_accuracy_power_npc = other.gun_fire_accuracy_power_npc;
                        gun_range_threshold = other.gun_range_threshold;
                        gun_range_threshold_variance_percent = other.gun_range_threshold_variance_percent;
                        gun_target_point_switch_time = other.gun_target_point_switch_time;
                        auto_turret_interval_time = other.auto_turret_interval_time;
                        auto_turret_burst_interval_time = other.auto_turret_burst_interval_time;
                        auto_turret_no_burst_interval_time = other.auto_turret_no_burst_interval_time;
                        auto_turret_burst_interval_variance_percent = other.auto_turret_burst_interval_variance_percent;
                    }
                }

                public partial class JobStruct : IClone<JobStruct>
                {
                    public partial struct AttackOrder
                    {
                        public int type;
                        public float distance;
                        public uint weapons;
                    }

                    public int range_threshold;
                    public Pub.AI.Personality.TOUGHNESS_TYPE scene_toughness_threshold;
                    public Pub.AI.Personality.TOUGHNESS_TYPE target_toughness_preference;
                    public float combat_drift_distance;
                    public Pub.AI.Personality.JobStruct.AttackOrder[] attack_order = new Pub.AI.Personality.JobStruct.AttackOrder[13];
                    public int[] attack_subtarget_order = new int[8];
                    public bool wait_for_leader_target;
                    public float maximum_leader_target_distance;
                    public int field_targeting;
                    public int loot_preference;
                    public Pub.AI.Personality.TOUGHNESS_TYPE loot_flee_threshold;
                    public int wanted_good_count;
                    public uint[] wanted_goods = new uint[16];
                    public Pub.AI.Personality.TOUGHNESS_TYPE flee_scene_threat_style;
                    public float flee_when_hull_damaged_percent;
                    public bool flee_when_leader_flees_style;
                    public bool flee_no_weapons_style;
                    public bool allow_player_targeting;
                    public float scan_chance;
                    public bool force_attack_formation;
                    public bool force_attack_formation_used;

                    public JobStruct Clone()
                    {
                        JobStruct copy = new JobStruct();
                        copy.CopyFrom(this);
                        return copy;
                    }

                    public void CopyFrom(JobStruct other)
                    {
                        range_threshold = other.range_threshold;
                        scene_toughness_threshold = other.scene_toughness_threshold;
                        target_toughness_preference = other.target_toughness_preference;
                        combat_drift_distance = other.combat_drift_distance;
                        global::System.Array.Copy(other.attack_order, attack_order, 13);
                        global::System.Array.Copy(other.attack_subtarget_order, attack_subtarget_order, 8);
                        wait_for_leader_target = other.wait_for_leader_target;
                        maximum_leader_target_distance = other.maximum_leader_target_distance;
                        field_targeting = other.field_targeting;
                        loot_preference = other.loot_preference;
                        loot_flee_threshold = other.loot_flee_threshold;
                        wanted_good_count = other.wanted_good_count;
                        global::System.Array.Copy(other.wanted_goods, wanted_goods, 16);
                        flee_scene_threat_style = other.flee_scene_threat_style;
                        flee_when_hull_damaged_percent = other.flee_when_hull_damaged_percent;
                        flee_when_leader_flees_style = other.flee_when_leader_flees_style;
                        flee_no_weapons_style = other.flee_no_weapons_style;
                        allow_player_targeting = other.allow_player_targeting;
                        scan_chance = other.scan_chance;
                        force_attack_formation = other.force_attack_formation;
                        force_attack_formation_used = other.force_attack_formation_used;
                    }
                }

                public partial class MineUseStruct
                {
                    public float mine_launch_interval;
                    public float mine_launch_cone_angle;
                    public float mine_launch_range;

                    public void CopyFrom(MineUseStruct other)
                    {
                        mine_launch_interval = other.mine_launch_interval;
                        mine_launch_cone_angle = other.mine_launch_cone_angle;
                        mine_launch_range = other.mine_launch_range;
                    }
                }

                public partial class MissileReactionStruct
                {
                    public float evade_break_missile_reaction_time;
                    public float evade_slide_missile_reaction_time;
                    public float evade_afterburn_missile_reaction_time;
                    public float evade_missile_distance;

                    public void CopyFrom(MissileReactionStruct other)
                    {
                        evade_break_missile_reaction_time = other.evade_break_missile_reaction_time;
                        evade_slide_missile_reaction_time = other.evade_slide_missile_reaction_time;
                        evade_afterburn_missile_reaction_time = other.evade_afterburn_missile_reaction_time;
                        evade_missile_distance = other.evade_missile_distance;
                    }
                }

                public partial class MissileUseStruct
                {
                    public float missile_launch_range;
                    public bool missile_launch_allow_out_of_range;
                    public float missile_launch_interval_time;
                    public float missile_launch_interval_variance_percent;
                    public float missile_launch_cone_angle;
                    public float anti_cruise_missile_min_distance;
                    public float anti_cruise_missile_max_distance;
                    public float anti_cruise_missile_pre_fire_delay;
                    public float anti_cruise_missile_interval_time;

                    public void CopyFrom(MissileUseStruct other)
                    {
                        missile_launch_range = other.missile_launch_range;
                        missile_launch_allow_out_of_range = other.missile_launch_allow_out_of_range;
                        missile_launch_interval_time = other.missile_launch_interval_time;
                        missile_launch_interval_variance_percent = other.missile_launch_interval_variance_percent;
                        missile_launch_cone_angle = other.missile_launch_cone_angle;
                        anti_cruise_missile_min_distance = other.anti_cruise_missile_min_distance;
                        anti_cruise_missile_max_distance = other.anti_cruise_missile_max_distance;
                        anti_cruise_missile_pre_fire_delay = other.anti_cruise_missile_pre_fire_delay;
                        anti_cruise_missile_interval_time = other.anti_cruise_missile_interval_time;
                    }
                }

                public partial class RepairUseStruct
                {
                    public float use_shield_repair_pre_delay;
                    public float use_shield_repair_at_damage_percent;
                    public float use_shield_repair_post_delay;
                    public float use_hull_repair_pre_delay;
                    public float use_hull_repair_at_damage_percent;
                    public float use_hull_repair_post_delay;

                    public void CopyFrom(RepairUseStruct other)
                    {
                        use_shield_repair_pre_delay = other.use_shield_repair_pre_delay;
                        use_shield_repair_at_damage_percent = other.use_shield_repair_at_damage_percent;
                        use_shield_repair_post_delay = other.use_shield_repair_post_delay;
                        use_hull_repair_pre_delay = other.use_hull_repair_pre_delay;
                        use_hull_repair_at_damage_percent = other.use_hull_repair_at_damage_percent;
                        use_hull_repair_post_delay = other.use_hull_repair_post_delay;
                    }
                }

                public partial class StrafeUseStruct
                {
                    public float strafe_run_away_distance;
                    public float strafe_attack_throttle;
                    public float strafe_turn_throttle;

                    public void CopyFrom(StrafeUseStruct other)
                    {
                        strafe_run_away_distance = other.strafe_run_away_distance;
                        strafe_attack_throttle = other.strafe_attack_throttle;
                        strafe_turn_throttle = other.strafe_turn_throttle;
                    }
                }

                public partial class TrailUseStruct
                {
                    public float trail_lock_cone_angle;
                    public float trail_break_time;
                    public float trail_min_no_lock_time;
                    public float trail_break_roll_throttle;
                    public bool trail_break_afterburner;
                    public float trail_max_turn_throttle;
                    public float trail_distance;

                    public void CopyFrom(TrailUseStruct other)
                    {
                        trail_lock_cone_angle = other.trail_lock_cone_angle;
                        trail_break_time = other.trail_break_time;
                        trail_min_no_lock_time = other.trail_min_no_lock_time;
                        trail_break_roll_throttle = other.trail_break_roll_throttle;
                        trail_break_afterburner = other.trail_break_afterburner;
                        trail_max_turn_throttle = other.trail_max_turn_throttle;
                        trail_distance = other.trail_distance;
                    }
                }

                public float get_range_threshold_value()
                {
                    if (job.range_threshold == 1)
                    {
                        return (float)(RANGE_THRESHOLD * (2.0 / 3.0));
                    }
                    if (job.range_threshold == 2)
                    {
                        return (float)(RANGE_THRESHOLD * (1.0 / 3.0));
                    }
                    return RANGE_THRESHOLD;
                }

                public float get_toughness_ratio(Pub.AI.Personality.TOUGHNESS_TYPE toughness)
                {
                    switch (toughness)
                    {
                        case TOUGHNESS_TYPE.EASIEST:
                            return 0.15f;
                        case TOUGHNESS_TYPE.EASY:
                            return 0.35f;
                        case TOUGHNESS_TYPE.EQUAL:
                            return 0.65f;
                        case TOUGHNESS_TYPE.HARD:
                            return 0.85f;
                        case TOUGHNESS_TYPE.HARDEST:
                            return 1.0f;
                    }
                    return 0.5f;
                }

                public const float SCAN_CHANCE_DEFAULT = -1.0f;
                public Pub.AI.Personality.EvadeDodgeUseStruct evade_dodge = new();
                public Pub.AI.Personality.EvadeBreakUseStruct evade_break = new();
                public Pub.AI.Personality.BuzzHeadTowardUseStruct buzz_head_toward = new();
                public Pub.AI.Personality.BuzzPassByUseStruct buzz_pass_by = new();
                public Pub.AI.Personality.TrailUseStruct trail = new();
                public Pub.AI.Personality.StrafeUseStruct strafe = new();
                public Pub.AI.Personality.EngineKillUseStruct engine_kill = new();
                public Pub.AI.Personality.RepairUseStruct repair = new();
                public Pub.AI.Personality.GunUseStruct gun = new();
                public Pub.AI.Personality.MineUseStruct mine = new();
                public Pub.AI.Personality.MissileUseStruct missile = new();
                public Pub.AI.Personality.DamageReactionStruct damage_reaction = new();
                public Pub.AI.Personality.MissileReactionStruct missile_reaction = new();
                public Pub.AI.Personality.CountermeasureUseStruct countermeasure = new();
                public Pub.AI.Personality.FormationUseStruct formation = new();
                public Pub.AI.Personality.JobStruct job = new();

                public Personality Clone()
                {
                    Personality copy = new Personality();
                    copy.CopyFrom(this);
                    return copy;
                }

                public void CopyFrom(Personality other)
                {
                    evade_dodge.CopyFrom(other.evade_dodge);
                    evade_break.CopyFrom(other.evade_break);
                    buzz_head_toward.CopyFrom(other.buzz_head_toward);
                    buzz_pass_by.CopyFrom(other.buzz_pass_by);
                    trail.CopyFrom(other.trail);
                    strafe.CopyFrom(other.strafe);
                    engine_kill.CopyFrom(other.engine_kill);
                    repair.CopyFrom(other.repair);
                    gun.CopyFrom(other.gun);
                    mine.CopyFrom(other.mine);
                    missile.CopyFrom(other.missile);
                    damage_reaction.CopyFrom(other.damage_reaction);
                    missile_reaction.CopyFrom(other.missile_reaction);
                    countermeasure.CopyFrom(other.countermeasure);
                    formation.CopyFrom(other.formation);
                    job.CopyFrom(other.job);
                }
            }
            public const float RANGE_THRESHOLD = 5000.0f;
        }
    }
}
