
namespace Liberty.Game.Common
{
    using static Liberty.Game.Common.Personality_cpp;

    internal static partial class Personality_cpp
    {
    }
}

namespace Liberty.Game.Server
{
    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class EvadeDodgeUseStruct
                {
                    public EvadeDodgeUseStruct()
                    {
                        evade_activate_range = 500.0f;
                        evade_dodge_style_weight[0] = 0.0f;
                        evade_dodge_style_weight[1] = 0.0f;
                        evade_dodge_style_weight[2] = 0.0f;
                        evade_dodge_style_weight[3] = 0.0f;
                        evade_dodge_cone_angle = 0.7853982f;
                        evade_dodge_cone_angle_variance_percent = 0.0f;
                        evade_dodge_waggle_axis_cone_angle = 0.0f;
                        evade_dodge_roll_angle = 0.0f;
                        evade_dodge_interval_time = 1.0f;
                        evade_dodge_interval_time_variance_percent = 0.0f;
                        evade_dodge_distance = 100.0f;
                        evade_dodge_time = 10.0f;
                        evade_dodge_slide_throttle = 0.6f;
                        evade_dodge_turn_throttle = 0.6f;
                        evade_dodge_corkscrew_turn_throttle = 0.15f;
                        evade_dodge_corkscrew_roll_throttle = 1.0f;
                        evade_dodge_corkscrew_roll_flip_direction = false;
                        evade_dodge_direction_weight[0] = 0.0f;
                        evade_dodge_direction_weight[1] = 0.0f;
                        evade_dodge_direction_weight[2] = 0.0f;
                        evade_dodge_direction_weight[3] = 0.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class EvadeBreakUseStruct
                {
                    public EvadeBreakUseStruct()
                    {
                        evade_break_direction_weight[0] = 0.0f;
                        evade_break_direction_weight[1] = 0.0f;
                        evade_break_direction_weight[2] = 0.0f;
                        evade_break_direction_weight[3] = 0.0f;
                        evade_break_time = 3.0f;
                        evade_break_interval_time = 100000.0f;
                        evade_break_afterburner_delay = 0.0f;
                        evade_break_afterburner_delay_variance_percent = 0.0f;
                        evade_break_roll_throttle = 0.0f;
                        evade_break_turn_throttle = 1.0f;
                        evade_break_attempt_reverse_time = 4.0f;
                        evade_break_reverse_distance = 150.0f;
                        evade_break_style_weight[0] = 0.0f;
                        evade_break_style_weight[1] = 0.0f;
                        evade_break_style_weight[2] = 0.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class BuzzHeadTowardUseStruct
                {
                    public BuzzHeadTowardUseStruct()
                    {
                        buzz_head_toward_style_weight[0] = 0.0f;
                        buzz_head_toward_style_weight[1] = 0.0f;
                        buzz_head_toward_style_weight[2] = 0.0f;
                        buzz_head_toward_engine_throttle = 1.0f;
                        buzz_head_toward_turn_throttle = 1.0f;
                        buzz_head_toward_roll_throttle = 0.0f;
                        buzz_head_toward_roll_flip_direction = false;
                        buzz_dodge_turn_throttle = 1.0f;
                        buzz_dodge_direction_weight[0] = 0.0f;
                        buzz_dodge_direction_weight[1] = 0.0f;
                        buzz_dodge_direction_weight[2] = 0.0f;
                        buzz_dodge_direction_weight[3] = 0.0f;
                        buzz_dodge_cone_angle = 0.7853982f;
                        buzz_dodge_cone_angle_variance_percent = 0.0f;
                        buzz_dodge_waggle_axis_cone_angle = 0.0f;
                        buzz_dodge_roll_angle = 0.0f;
                        buzz_dodge_interval_time = 2.0f;
                        buzz_dodge_interval_time_variance_percent = 0.0f;
                        buzz_slide_throttle = 1.0f;
                        buzz_slide_interval_time = 2.0f;
                        buzz_slide_interval_time_variance_percent = 0.4f;
                        buzz_min_distance_to_head_toward = 400.0f;
                        buzz_min_distance_to_head_toward_variance_percent = 1.0f;
                        buzz_max_time_to_head_away = 4.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class BuzzPassByUseStruct
                {
                    public BuzzPassByUseStruct()
                    {
                        buzz_pass_by_style_weight[0] = 0.0f;
                        buzz_pass_by_style_weight[1] = 0.0f;
                        buzz_pass_by_style_weight[2] = 0.0f;
                        buzz_distance_to_pass_by = 100.0f;
                        buzz_pass_by_time = 3.0f;
                        buzz_break_direction_weight[0] = 0.0f;
                        buzz_break_direction_weight[1] = 0.0f;
                        buzz_break_direction_weight[2] = 0.0f;
                        buzz_break_direction_weight[3] = 0.0f;
                        buzz_break_direction_cone_angle = 0.0f;
                        buzz_break_turn_throttle = 1.0f;
                        buzz_pass_by_roll_throttle = 0.0f;
                        buzz_drop_bomb_on_pass_by = false;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class TrailUseStruct
                {
                    public TrailUseStruct()
                    {
                        trail_lock_cone_angle = 0.5235988f;
                        trail_break_time = 2.5f;
                        trail_min_no_lock_time = 4.0f;
                        trail_break_roll_throttle = 0.0f;
                        trail_break_afterburner = false;
                        trail_max_turn_throttle = 1.0f;
                        trail_distance = 150.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class StrafeUseStruct
                {
                    public StrafeUseStruct()
                    {
                        strafe_run_away_distance = 300.0f;
                        strafe_attack_throttle = 1.0f;
                        strafe_turn_throttle = 1.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class EngineKillUseStruct
                {
                    public EngineKillUseStruct()
                    {
                        engine_kill_search_time = 6.0f;
                        engine_kill_face_time = 3.0f;
                        engine_kill_use_afterburner = 0.0f;
                        engine_kill_afterburner_time = 0.5f;
                        engine_kill_max_target_distance = 700.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class RepairUseStruct
                {
                    public RepairUseStruct()
                    {
                        use_shield_repair_pre_delay = 2.0f;
                        use_shield_repair_at_damage_percent = 0.5f;
                        use_shield_repair_post_delay = 3.0f;
                        use_hull_repair_pre_delay = 1.0f;
                        use_hull_repair_post_delay = 1.0f;
                        use_hull_repair_at_damage_percent = 0.5f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class GunUseStruct
                {
                    public GunUseStruct()
                    {
                        gun_fire_interval_time = 0.0f;
                        gun_fire_interval_variance_percent = 0.5f;
                        gun_fire_burst_interval_time = 1.5f;
                        gun_fire_burst_interval_variance_percent = 0.1f;
                        gun_fire_no_burst_interval_time = 0.1f;
                        gun_fire_accuracy_cone_angle = 0.0f;
                        gun_fire_accuracy_power = 1.0f;
                        gun_fire_accuracy_power_npc = 6.0f;
                        gun_range_threshold = 1.0f;
                        gun_range_threshold_variance_percent = 0.2f;
                        gun_target_point_switch_time = 1.5f;
                        fire_style = 0;
                        auto_turret_interval_time = 0.0f;
                        auto_turret_burst_interval_time = 1.0f;
                        auto_turret_no_burst_interval_time = 0.0f;
                        auto_turret_burst_interval_variance_percent = 0.1f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class MineUseStruct
                {
                    public MineUseStruct()
                    {
                        mine_launch_interval = 0.0f;
                        mine_launch_cone_angle = 0.3926991f;
                        mine_launch_range = 400.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class MissileUseStruct
                {
                    public MissileUseStruct()
                    {
                        missile_launch_interval_time = 5.0f;
                        missile_launch_interval_variance_percent = 0.4f;
                        missile_launch_cone_angle = 0.3926991f;
                        missile_launch_range = -1.0f;
                        missile_launch_allow_out_of_range = false;
                        anti_cruise_missile_min_distance = 300.0f;
                        anti_cruise_missile_max_distance = 2500.0f;
                        anti_cruise_missile_pre_fire_delay = 2.0f;
                        anti_cruise_missile_interval_time = 5.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class DamageReactionStruct
                {
                    public DamageReactionStruct()
                    {
                        evade_break_damage_trigger_percent = 1.0f;
                        evade_dodge_more_damage_trigger_percent = 0.2f;
                        drop_mines_damage_trigger_percent = 1.0f;
                        drop_mines_damage_trigger_time = 1.0f;
                        engine_kill_face_damage_trigger_percent = 1.0f;
                        engine_kill_face_damage_trigger_time = 2.0f;
                        roll_damage_trigger_percent = 1.0f;
                        roll_damage_trigger_time = 1.0f;
                        afterburner_damage_trigger_percent = 1.0f;
                        afterburner_damage_trigger_time = 1.5f;
                        brake_reverse_damage_trigger_percent = 1.0f;
                        fire_missiles_damage_trigger_percent = 1.0f;
                        fire_missiles_damage_trigger_time = 0.5f;
                        fire_guns_damage_trigger_percent = 1.0f;
                        fire_guns_damage_trigger_time = 1.0f;
                        unknown3C = 0;
                        unknown40 = 0;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class MissileReactionStruct
                {
                    public MissileReactionStruct()
                    {
                        evade_break_missile_reaction_time = 0.0f;
                        evade_slide_missile_reaction_time = 0.0f;
                        evade_afterburn_missile_reaction_time = 0.0f;
                        evade_missile_distance = 250.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class CountermeasureUseStruct
                {
                    public CountermeasureUseStruct()
                    {
                        countermeasure_active_time = 1.0f;
                        countermeasure_unactive_time = 0.0f;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class FormationUseStruct
                {
                    public FormationUseStruct()
                    {
                        force_attack_formation_active_time = 1.0f;
                        force_attack_formation_unactive_time = 0.0f;
                        break_formation_damage_trigger_percent = 1.0f;
                        break_formation_damage_trigger_time = 4.0f;
                        break_apart_formation_damage_trigger_percent = 1.0f;
                        break_apart_formation_damage_trigger_time = 4.0f;
                        break_formation_missile_reaction_time = 0.0f;
                        break_apart_formation_missile_reaction_time = 4.0f;
                        break_apart_formation_on_buzz_head_toward = false;
                        break_formation_on_buzz_head_toward_time = 4.0f;
                        regroup_formation_on_buzz_head_toward = false;
                        break_apart_formation_on_buzz_pass_by = false;
                        break_formation_on_buzz_pass_by_time = 4.0f;
                        regroup_formation_on_buzz_pass_by = false;
                        break_apart_formation_on_evade_dodge = false;
                        break_formation_on_evade_dodge_time = 4.0f;
                        regroup_formation_on_evade_dodge = false;
                        break_apart_formation_on_evade_break = false;
                        break_formation_on_evade_break_time = 4.0f;
                        regroup_formation_on_evade_break = false;
                        formation_exit_mode = 5;
                        formation_exit_max_time = 0.0f;
                        formation_exit_top_turn_break_away_throttle = 1.0f;
                        formation_exit_roll_outrun_throttle = 0.0f;
                        leader_makes_me_tougher = false;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public partial class JobStruct
                {
                    public JobStruct()
                    {
                        flee_scene_threat_style = TOUGHNESS_TYPE.HARD;
                        flee_when_hull_damaged_percent = 0.0f;
                        flee_when_leader_flees_style = true;
                        flee_no_weapons_style = true;
                        maximum_leader_target_distance = 5000.0f;
                        combat_drift_distance = 10000.0f;
                        range_threshold = 0;
                        scene_toughness_threshold = TOUGHNESS_TYPE.EQUAL;
                        target_toughness_preference = TOUGHNESS_TYPE.EQUAL;
                        scan_chance = SCAN_CHANCE_DEFAULT;
                        attack_order[0].type = 11;
                        attack_order[0].distance = 5000.0f;
                        attack_order[0].weapons = 15;
                        attack_order[1].type = 12;
                        attack_subtarget_order[0] = 6;
                        attack_subtarget_order[1] = 7;
                        field_targeting = 3;
                        allow_player_targeting = true;
                        loot_preference = 0;
                        loot_flee_threshold = TOUGHNESS_TYPE.EQUAL;
                        wanted_good_count = 0;
                        force_attack_formation = false;
                        force_attack_formation_used = false;
                    }
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class Personality
            {
                public Personality()
                {
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class SetPersonalityParams
            {
                public SetPersonalityParams() : base(OP_TYPE.OP_SET_PERSONALITY)
                {
                    stateGraph = -1;
                    contentCallback = KEEP;
                    directiveCallback = KEEP;
                    personalityValid = false;
                }

                public override bool validate()
                {
                    return stateGraph != -1;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class SetZoneBehaviorParams
            {
                public SetZoneBehaviorParams() : base(OP_TYPE.OP_SET_ZONE_BEHAVIOR)
                {
                    zoneType = 0;
                    mode = 2;
                    position = new Vector(0.0f, 0.0f, 0.0f);
                    @object = 0;
                    corner1 = new Vector(0.0f, 0.0f, 0.0f);
                    corner2 = new Vector(0.0f, 0.0f, 0.0f);
                    radius = 0.0f;
                }

                public override bool validate()
                {
                    if (mode != 2)
                    {
                        if (radius == 0.0f)
                        {
                            return false;
                        }
                        if (@object == 0)
                        {
                            return position.MagnitudeSquared() > 0.0f;
                        }
                    }
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class SetFlagParams
            {
                public SetFlagParams() : base(OP_TYPE.OP_SET_FLAG)
                {
                    flag = 2;
                    value = false;
                }

                public override bool validate()
                {
                    return flag != 2;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveGotoOp
            {
                public DirectiveGotoOp() : base(OP_TYPE.OP_DIRECTIVE_GOTO)
                {
                    target = 0;
                    gotoType = 3;
                    position = new Vector(0.0f, 0.0f, 0.0f);
                    thrust = -1.0f;
                    keepMoving = false;
                    unknown59 = true;
                    forceCruise = false;
                    noCruise = false;
                    paceObject = 0;
                    paceNearDistance = 200.0f;
                    paceSpeedRatio = 0.0f;
                    noAvoidance = false;
                    range = 500.0f;
                    paceFarDistance = 500.0f;
                    spline.points[0] = new Vector(0.0f, 0.0f, 0.0f);
                    spline.points[1] = new Vector(0.0f, 0.0f, 0.0f);
                    spline.points[2] = new Vector(0.0f, 0.0f, 0.0f);
                    spline.points[3] = new Vector(0.0f, 0.0f, 0.0f);
                }

                public override bool validate()
                {
                    if (target != 0 &&
                        !(position.X * position.X <= 0.0f && position.Y * position.Y <= 0.0f && position.Z * position.Z <= 0.0f))
                    {
                        return false;
                    }
                    if (range < 0.0f)
                    {
                        return false;
                    }
                    if (forceCruise && noCruise)
                    {
                        return false;
                    }
                    if (paceNearDistance > paceFarDistance)
                    {
                        return false;
                    }
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveFollowOp
            {
                public DirectiveFollowOp() : base(OP_TYPE.OP_DIRECTIVE_FOLLOW)
                {
                    target = 0;
                    distance = 150.0f;
                    offset = new Vector(0.0f, 0.0f, 0.0f);
                    maxRange = 400.0f;
                }

                public override bool validate()
                {
                    return target != 0;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveTrailOp
            {
                public DirectiveTrailOp() : base(OP_TYPE.OP_DIRECTIVE_TRAIL)
                {
                    target = 0;
                    distance = 150.0f;
                    unknown14 = 0;
                    unknown18 = 0;
                }

                public override bool validate()
                {
                    return target != 0;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveStrafeOp
            {
                public DirectiveStrafeOp() : base(OP_TYPE.OP_DIRECTIVE_STRAFE)
                {
                    target = 0;
                }

                public override bool validate()
                {
                    return target != 0;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveFaceOp
            {
                public DirectiveFaceOp() : base(OP_TYPE.OP_DIRECTIVE_FACE)
                {
                    faceType = 0;
                    target = 0;
                    position = new Vector(0.0f, 0.0f, 0.0f);
                    engineKill = true;
                }

                public override bool validate()
                {
                    if (faceType == 0)
                    {
                        return false;
                    }
                    if (faceType == 1 && target == 0)
                    {
                        return false;
                    }
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveRamOp
            {
                public DirectiveRamOp() : base(OP_TYPE.OP_DIRECTIVE_RAM)
                {
                    target = 0;
                }

                public override bool validate()
                {
                    return target != 0;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveTractorBeamOp
            {
                public DirectiveTractorBeamOp() : base(OP_TYPE.OP_DIRECTIVE_TRACTOR_BEAM)
                {
                    target = 0;
                    unknown10 = true;
                }

                public override bool validate()
                {
                    return target != 0;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveFormationOp
            {
                public DirectiveFormationOp() : base(OP_TYPE.OP_DIRECTIVE_FORMATION)
                {
                }

                public override bool validate()
                {
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveEvadeOp
            {
                public DirectiveEvadeOp() : base(OP_TYPE.OP_DIRECTIVE_EVADE)
                {
                    target = 0;
                }

                public override bool validate()
                {
                    return target != 0;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveDrasticEvadeOp
            {
                public DirectiveDrasticEvadeOp() : base(OP_TYPE.OP_DIRECTIVE_DRASTIC_EVADE)
                {
                    unknown20 = 0;
                    unknown24 = new Vector(0.0f, 0.0f, 0.0f);
                    nudge = new Vector(0.0f, 0.0f, 0.0f);
                    evadeType = 0;
                    time = 1.0f;
                }

                public override bool validate()
                {
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveDockOp
            {
                public DirectiveDockOp() : base(OP_TYPE.OP_DIRECTIVE_DOCK)
                {
                    target = 0;
                    directionRing = 0;
                    useIndex = false;
                    index = -1;
                    paceObject = 0;
                    paceNearDistance = 200.0f;
                    paceFarDistance = 500.0f;
                    paceSpeedRatio = 0.0f;
                }

                public override bool validate()
                {
                    if (target == 0)
                    {
                        return false;
                    }
                    if (useIndex && index == -1)
                    {
                        return false;
                    }
                    if (paceNearDistance > paceFarDistance)
                    {
                        return false;
                    }
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveLaunchOp
            {
                public DirectiveLaunchOp() : base(OP_TYPE.OP_DIRECTIVE_LAUNCH)
                {
                    target = 0;
                    index = -1;
                    terminal = 0;
                }

                public override bool validate()
                {
                    if (target == 0)
                    {
                        return false;
                    }
                    if (index == -1)
                    {
                        return false;
                    }
                    if (terminal == 0)
                    {
                        return false;
                    }
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveInstantTradelaneOp
            {
                public DirectiveInstantTradelaneOp() : base(OP_TYPE.OP_DIRECTIVE_INSTANT_TRADELANE)
                {
                    target = 0;
                    nextRing = 0;
                    position = 0.0f;
                }

                public override bool validate()
                {
                    return target != 0;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveDelayOp
            {
                public DirectiveDelayOp() : base(OP_TYPE.OP_DIRECTIVE_DELAY)
                {
                    time = 0.0f;
                }

                public override bool validate()
                {
                    return time != 0.0f;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveCancelOp
            {
                public DirectiveCancelOp() : base(OP_TYPE.OP_DIRECTIVE_CANCEL)
                {
                }

                public override bool validate()
                {
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveWaitForPlayerManeuverOp
            {
                public DirectiveWaitForPlayerManeuverOp() :
                    base(OP_TYPE.OP_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER)
                {
                }

                public override bool validate()
                {
                    int behavior = BehaviorTypes.get_behavior_id(maneuver);
                    return behavior < 21 && behavior != -1;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveWaitForShip
            {
                public DirectiveWaitForShip() : base(OP_TYPE.OP_DIRECTIVE_WAIT_FOR_SHIP)
                {
                    target = 0;
                }

                public override bool validate()
                {
                    return target != 0;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveIdleOp
            {
                public DirectiveIdleOp() : base(OP_TYPE.OP_DIRECTIVE_IDLE)
                {
                }

                public override bool validate()
                {
                    return true;
                }
            }
        }
    }

    public static partial class Pub
    {
        public static partial class AI
        {
            public partial class DirectiveGuideOp
            {
                public DirectiveGuideOp() : base(OP_TYPE.OP_DIRECTIVE_GUIDE)
                {
                    lead = true;
                    period = 10.0f;
                    maxAngle = MathConstants.Pi / 8;
                    unknownAC = 3;
                    maxClosing = 10.0f;
                    minClosing = -10.0f;
                    range = 400.0f;
                }

                public override bool validate()
                {
                    return gotoOp.validate() && followOp.validate();
                }
            }
        }
    }
}
