use crate::common::Archetype;
use crate::common::ArchetypeNameValue;
use crate::common::AttackWeapons;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::LootPreference;
use crate::common::NicknameId;
use crate::common::ai::BreakAwayStyle;
use crate::common::ai::DodgeStyle;
use crate::common::ai::HeadTowardStyle;
use crate::common::ai::PassByStyle;
use crate::common::ai::PickedDirection;
use crate::server::AttackSubtarget;
use crate::server::AttackTarget;
use crate::server::FieldTargeting;
use crate::server::FireStyle;
use crate::server::FormationExitMode;
use crate::server::ShipAiPersonalityBuzzHeadTowardUse;
use crate::server::ShipAiPersonalityBuzzPassByUse;
use crate::server::ShipAiPersonalityCountermeasureUse;
use crate::server::ShipAiPersonalityDamageReactionSettings;
use crate::server::ShipAiPersonalityEngineKillUse;
use crate::server::ShipAiPersonalityEvadeBreakUse;
use crate::server::ShipAiPersonalityEvadeDodgeUse;
use crate::server::ShipAiPersonalityFormationUse;
use crate::server::ShipAiPersonalityGunUse;
use crate::server::ShipAiPersonalityJobSettings;
use crate::server::ShipAiPersonalityMineUse;
use crate::server::ShipAiPersonalityMissileReactionSettings;
use crate::server::ShipAiPersonalityMissileUse;
use crate::server::ShipAiPersonalityRepairUse;
use crate::server::ShipAiPersonalityStrafeUse;
use crate::server::ShipAiPersonalityToughnessType;
use crate::server::ShipAiPersonalityTrailUse;
use liberty_engine::mathematics::MathConstants;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use liberty_platform::find_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static PERSONALITY_BLOCKS_EVADE_DODGE_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityEvadeDodgeUse>>> = PersonalityBlocks::initial_evade_dodge_fields();
    static PERSONALITY_BLOCKS_EVADE_BREAK_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityEvadeBreakUse>>> = PersonalityBlocks::initial_evade_break_fields();
    static PERSONALITY_BLOCKS_BUZZ_HEAD_TOWARD_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityBuzzHeadTowardUse>>> = PersonalityBlocks::initial_buzz_head_toward_fields();
    static PERSONALITY_BLOCKS_BUZZ_PASS_BY_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityBuzzPassByUse>>> = PersonalityBlocks::initial_buzz_pass_by_fields();
    static PERSONALITY_BLOCKS_TRAIL_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityTrailUse>>> = PersonalityBlocks::initial_trail_fields();
    static PERSONALITY_BLOCKS_STRAFE_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityStrafeUse>>> = PersonalityBlocks::initial_strafe_fields();
    static PERSONALITY_BLOCKS_ENGINE_KILL_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityEngineKillUse>>> = PersonalityBlocks::initial_engine_kill_fields();
    static PERSONALITY_BLOCKS_REPAIR_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityRepairUse>>> = PersonalityBlocks::initial_repair_fields();
    static PERSONALITY_BLOCKS_GUN_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityGunUse>>> = PersonalityBlocks::initial_gun_fields();
    static PERSONALITY_BLOCKS_MINE_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityMineUse>>> = PersonalityBlocks::initial_mine_fields();
    static PERSONALITY_BLOCKS_MISSILE_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityMissileUse>>> = PersonalityBlocks::initial_missile_fields();
    static PERSONALITY_BLOCKS_DAMAGE_REACTION_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityDamageReactionSettings>>> = PersonalityBlocks::initial_damage_reaction_fields();
    static PERSONALITY_BLOCKS_MISSILE_REACTION_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityMissileReactionSettings>>> = PersonalityBlocks::initial_missile_reaction_fields();
    static PERSONALITY_BLOCKS_COUNTERMEASURE_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityCountermeasureUse>>> = PersonalityBlocks::initial_countermeasure_fields();
    static PERSONALITY_BLOCKS_FORMATION_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityFormationUse>>> = PersonalityBlocks::initial_formation_fields();
    static PERSONALITY_BLOCKS_JOB_FIELDS: Rc<IniFields<Rc<ShipAiPersonalityJobSettings>>> = PersonalityBlocks::initial_job_fields();
    static PERSONALITY_BLOCKS_DIRECTIONS: RefCell<Vec<Rc<ArchetypeNameValue<PickedDirection>>>> = RefCell::new(PersonalityBlocks::initial_directions());
    static PERSONALITY_BLOCKS_EVADE_DODGE_STYLES: RefCell<Vec<Rc<ArchetypeNameValue<DodgeStyle>>>> = RefCell::new(PersonalityBlocks::initial_evade_dodge_styles());
    static PERSONALITY_BLOCKS_EVADE_BREAK_STYLES: RefCell<Vec<Rc<ArchetypeNameValue<BreakAwayStyle>>>> = RefCell::new(PersonalityBlocks::initial_evade_break_styles());
    static PERSONALITY_BLOCKS_BUZZ_HEAD_TOWARD_STYLES: RefCell<Vec<Rc<ArchetypeNameValue<HeadTowardStyle>>>> = RefCell::new(PersonalityBlocks::initial_buzz_head_toward_styles());
    static PERSONALITY_BLOCKS_BUZZ_PASS_BY_STYLES: RefCell<Vec<Rc<ArchetypeNameValue<PassByStyle>>>> = RefCell::new(PersonalityBlocks::initial_buzz_pass_by_styles());
    static PERSONALITY_BLOCKS_FORMATION_EXIT_MODES: RefCell<Vec<Rc<ArchetypeNameValue<FormationExitMode>>>> = RefCell::new(PersonalityBlocks::initial_formation_exit_modes());
    static PERSONALITY_BLOCKS_FIRE_STYLES: RefCell<Vec<Rc<ArchetypeNameValue<FireStyle>>>> = RefCell::new(PersonalityBlocks::initial_fire_styles());
    static PERSONALITY_BLOCKS_TOUGHNESSES: RefCell<Vec<Rc<ArchetypeNameValue<ShipAiPersonalityToughnessType>>>> = RefCell::new(PersonalityBlocks::initial_toughnesses());
    static PERSONALITY_BLOCKS_FIELD_TARGETINGS: RefCell<Vec<Rc<ArchetypeNameValue<FieldTargeting>>>> = RefCell::new(PersonalityBlocks::initial_field_targetings());
    static PERSONALITY_BLOCKS_ATTACK_TARGETS: RefCell<Vec<Rc<ArchetypeNameValue<AttackTarget>>>> = RefCell::new(PersonalityBlocks::initial_attack_targets());
    static PERSONALITY_BLOCKS_SUB_TARGETS: RefCell<Vec<Rc<ArchetypeNameValue<AttackSubtarget>>>> = RefCell::new(PersonalityBlocks::initial_sub_targets());
}

pub struct PersonalityBlocks;

impl PersonalityBlocks {
    fn initial_evade_dodge_fields() -> Rc<IniFields<Rc<ShipAiPersonalityEvadeDodgeUse>>> {
        IniFields::<Rc<ShipAiPersonalityEvadeDodgeUse>>::new()
            .with("evade_activate_range", |block, ini| {
                block.evade_activate_range.set(ini.get_float(0))
            })
            .with("evade_dodge_cone_angle", |block, ini| {
                block.evade_dodge_cone_angle.set(Self::read_angle(ini))
            })
            .with("evade_dodge_cone_angle_variance_percent", |block, ini| {
                block
                    .evade_dodge_cone_angle_variance_percent
                    .set(ini.get_float(0))
            })
            .with("evade_dodge_waggle_axis_cone_angle", |block, ini| {
                block
                    .evade_dodge_waggle_axis_cone_angle
                    .set(Self::read_angle(ini))
            })
            .with("evade_dodge_roll_angle", |block, ini| {
                block.evade_dodge_roll_angle.set(Self::read_angle(ini))
            })
            .with("evade_dodge_interval_time", |block, ini| {
                block.evade_dodge_interval_time.set(ini.get_float(0))
            })
            .with(
                "evade_dodge_interval_time_variance_percent",
                |block, ini| {
                    block
                        .evade_dodge_interval_time_variance_percent
                        .set(ini.get_float(0))
                },
            )
            .with("evade_dodge_distance", |block, ini| {
                block.evade_dodge_distance.set(ini.get_float(0))
            })
            .with("evade_dodge_time", |block, ini| {
                block.evade_dodge_time.set(ini.get_float(0))
            })
            .with("evade_dodge_slide_throttle", |block, ini| {
                block.evade_dodge_slide_throttle.set(ini.get_float(0))
            })
            .with("evade_dodge_turn_throttle", |block, ini| {
                block.evade_dodge_turn_throttle.set(ini.get_float(0))
            })
            .with("evade_dodge_corkscrew_roll_throttle", |block, ini| {
                block
                    .evade_dodge_corkscrew_roll_throttle
                    .set(ini.get_float(0))
            })
            .with("evade_dodge_corkscrew_roll_flip_direction", |block, ini| {
                block
                    .evade_dodge_corkscrew_roll_flip_direction
                    .set(Self::read_bool(ini))
            })
            .with("evade_dodge_corkscrew_turn_throttle", |block, ini| {
                block
                    .evade_dodge_corkscrew_turn_throttle
                    .set(ini.get_float(0))
            })
            .with("evade_dodge_direction_weight", |block, ini| {
                if let Some((direction, weight)) =
                    Self::read_weight(ini, &Self::with_directions(|names| names.borrow().clone()))
                {
                    let mut weights = block.evade_dodge_direction_weight.get();
                    weights.set(direction, weight);
                    block.evade_dodge_direction_weight.set(weights);
                }
            })
            .with("evade_dodge_style_weight", |block, ini| {
                if let Some((style, weight)) = Self::read_weight(
                    ini,
                    &Self::with_evade_dodge_styles(|names| names.borrow().clone()),
                ) {
                    block.evade_dodge_style_weight.borrow_mut()[style as i32 as usize] = weight;
                }
            })
    }
    fn evade_dodge_fields() -> Rc<IniFields<Rc<ShipAiPersonalityEvadeDodgeUse>>> {
        PERSONALITY_BLOCKS_EVADE_DODGE_FIELDS.with(Clone::clone)
    }
    fn initial_evade_break_fields() -> Rc<IniFields<Rc<ShipAiPersonalityEvadeBreakUse>>> {
        IniFields::<Rc<ShipAiPersonalityEvadeBreakUse>>::new()
            .with("evade_break_time", |block, ini| {
                block.evade_break_time.set(ini.get_float(0))
            })
            .with("evade_break_interval_time", |block, ini| {
                block.evade_break_interval_time.set(ini.get_float(0))
            })
            .with("evade_break_afterburner_delay", |block, ini| {
                block.evade_break_afterburner_delay.set(ini.get_float(0))
            })
            .with(
                "evade_break_afterburner_delay_variance_percent",
                |block, ini| {
                    block
                        .evade_break_afterburner_delay_variance_percent
                        .set(ini.get_float(0))
                },
            )
            .with("evade_break_direction_weight", |block, ini| {
                if let Some((direction, weight)) =
                    Self::read_weight(ini, &Self::with_directions(|names| names.borrow().clone()))
                {
                    let mut weights = block.evade_break_direction_weight.get();
                    weights.set(direction, weight);
                    block.evade_break_direction_weight.set(weights);
                }
            })
            .with("evade_break_roll_throttle", |block, ini| {
                block.evade_break_roll_throttle.set(ini.get_float(0))
            })
            .with("evade_break_turn_throttle", |block, ini| {
                block.evade_break_turn_throttle.set(ini.get_float(0))
            })
            .with("evade_break_style_weight", |block, ini| {
                if let Some((style, weight)) = Self::read_weight(
                    ini,
                    &Self::with_evade_break_styles(|names| names.borrow().clone()),
                ) {
                    block.evade_break_style_weight.borrow_mut()[style as i32 as usize] = weight;
                }
            })
            .with("evade_break_attempt_reverse_time", |block, ini| {
                block.evade_break_attempt_reverse_time.set(ini.get_float(0))
            })
            .with("evade_break_reverse_distance", |block, ini| {
                block.evade_break_reverse_distance.set(ini.get_float(0))
            })
    }
    fn evade_break_fields() -> Rc<IniFields<Rc<ShipAiPersonalityEvadeBreakUse>>> {
        PERSONALITY_BLOCKS_EVADE_BREAK_FIELDS.with(Clone::clone)
    }
    fn initial_buzz_head_toward_fields() -> Rc<IniFields<Rc<ShipAiPersonalityBuzzHeadTowardUse>>> {
        IniFields::<Rc<ShipAiPersonalityBuzzHeadTowardUse>>::new()
            .with("buzz_head_toward_style_weight", |block, ini| {
                if let Some((style, weight)) = Self::read_weight(
                    ini,
                    &Self::with_buzz_head_toward_styles(|names| names.borrow().clone()),
                ) {
                    block.buzz_head_toward_style_weight.borrow_mut()[style as i32 as usize] =
                        weight;
                }
            })
            .with("buzz_min_distance_to_head_toward", |block, ini| {
                block.buzz_min_distance_to_head_toward.set(ini.get_float(0))
            })
            .with(
                "buzz_min_distance_to_head_toward_variance_percent",
                |block, ini| {
                    block
                        .buzz_min_distance_to_head_toward_variance_percent
                        .set(ini.get_float(0))
                },
            )
            .with("buzz_max_time_to_head_away", |block, ini| {
                block.buzz_max_time_to_head_away.set(ini.get_float(0))
            })
            .with("buzz_head_toward_engine_throttle", |block, ini| {
                block.buzz_head_toward_engine_throttle.set(ini.get_float(0))
            })
            .with("buzz_head_toward_turn_throttle", |block, ini| {
                block.buzz_head_toward_turn_throttle.set(ini.get_float(0))
            })
            .with("buzz_head_toward_roll_throttle", |block, ini| {
                block.buzz_head_toward_roll_throttle.set(ini.get_float(0))
            })
            .with("buzz_head_toward_roll_flip_direction", |block, ini| {
                block
                    .buzz_head_toward_roll_flip_direction
                    .set(Self::read_bool(ini))
            })
            .with("buzz_slide_throttle", |block, ini| {
                block.buzz_slide_throttle.set(ini.get_float(0))
            })
            .with("buzz_slide_interval_time", |block, ini| {
                block.buzz_slide_interval_time.set(ini.get_float(0))
            })
            .with("buzz_slide_interval_time_variance_percent", |block, ini| {
                block
                    .buzz_slide_interval_time_variance_percent
                    .set(ini.get_float(0))
            })
            .with("buzz_dodge_direction_weight", |block, ini| {
                if let Some((direction, weight)) =
                    Self::read_weight(ini, &Self::with_directions(|names| names.borrow().clone()))
                {
                    let mut weights = block.buzz_dodge_direction_weight.get();
                    weights.set(direction, weight);
                    block.buzz_dodge_direction_weight.set(weights);
                }
            })
            .with("buzz_dodge_turn_throttle", |block, ini| {
                block.buzz_dodge_turn_throttle.set(ini.get_float(0))
            })
            .with("buzz_dodge_cone_angle", |block, ini| {
                block.buzz_dodge_cone_angle.set(Self::read_angle(ini))
            })
            .with("buzz_dodge_cone_angle_variance_percent", |block, ini| {
                block
                    .buzz_dodge_cone_angle_variance_percent
                    .set(ini.get_float(0))
            })
            .with("buzz_dodge_waggle_axis_cone_angle", |block, ini| {
                block
                    .buzz_dodge_waggle_axis_cone_angle
                    .set(Self::read_angle(ini))
            })
            .with("buzz_dodge_roll_angle", |block, ini| {
                block.buzz_dodge_roll_angle.set(Self::read_angle(ini))
            })
            .with("buzz_dodge_interval_time", |block, ini| {
                block.buzz_dodge_interval_time.set(ini.get_float(0))
            })
            .with("buzz_dodge_interval_time_variance_percent", |block, ini| {
                block
                    .buzz_dodge_interval_time_variance_percent
                    .set(ini.get_float(0))
            })
    }
    fn buzz_head_toward_fields() -> Rc<IniFields<Rc<ShipAiPersonalityBuzzHeadTowardUse>>> {
        PERSONALITY_BLOCKS_BUZZ_HEAD_TOWARD_FIELDS.with(Clone::clone)
    }
    fn initial_buzz_pass_by_fields() -> Rc<IniFields<Rc<ShipAiPersonalityBuzzPassByUse>>> {
        IniFields::<Rc<ShipAiPersonalityBuzzPassByUse>>::new()
            .with("buzz_pass_by_style_weight", |block, ini| {
                if let Some((style, weight)) = Self::read_weight(
                    ini,
                    &Self::with_buzz_pass_by_styles(|names| names.borrow().clone()),
                ) {
                    block.buzz_pass_by_style_weight.borrow_mut()[style as i32 as usize] = weight;
                }
            })
            .with("buzz_distance_to_pass_by", |block, ini| {
                block.buzz_distance_to_pass_by.set(ini.get_float(0))
            })
            .with("buzz_pass_by_time", |block, ini| {
                block.buzz_pass_by_time.set(ini.get_float(0))
            })
            .with("buzz_break_direction_weight", |block, ini| {
                if let Some((direction, weight)) =
                    Self::read_weight(ini, &Self::with_directions(|names| names.borrow().clone()))
                {
                    let mut weights = block.buzz_break_direction_weight.get();
                    weights.set(direction, weight);
                    block.buzz_break_direction_weight.set(weights);
                }
            })
            .with("buzz_break_turn_throttle", |block, ini| {
                block.buzz_break_turn_throttle.set(ini.get_float(0))
            })
            .with("buzz_pass_by_roll_throttle", |block, ini| {
                block.buzz_pass_by_roll_throttle.set(ini.get_float(0))
            })
            .with("buzz_drop_bomb_on_pass_by", |block, ini| {
                block.buzz_drop_bomb_on_pass_by.set(Self::read_bool(ini))
            })
    }
    fn buzz_pass_by_fields() -> Rc<IniFields<Rc<ShipAiPersonalityBuzzPassByUse>>> {
        PERSONALITY_BLOCKS_BUZZ_PASS_BY_FIELDS.with(Clone::clone)
    }
    fn initial_trail_fields() -> Rc<IniFields<Rc<ShipAiPersonalityTrailUse>>> {
        IniFields::<Rc<ShipAiPersonalityTrailUse>>::new()
            .with("trail_lock_cone_angle", |block, ini| {
                block.trail_lock_cone_angle.set(Self::read_angle(ini))
            })
            .with("trail_break_time", |block, ini| {
                block.trail_break_time.set(ini.get_float(0))
            })
            .with("trail_min_no_lock_time", |block, ini| {
                block.trail_min_no_lock_time.set(ini.get_float(0))
            })
            .with("trail_break_roll_throttle", |block, ini| {
                block.trail_break_roll_throttle.set(ini.get_float(0))
            })
            .with("trail_break_afterburner", |block, ini| {
                block.trail_break_afterburner.set(Self::read_bool(ini))
            })
            .with("trail_max_turn_throttle", |block, ini| {
                block.trail_max_turn_throttle.set(ini.get_float(0))
            })
            .with("trail_distance", |block, ini| {
                block.trail_distance.set(ini.get_float(0))
            })
    }
    fn trail_fields() -> Rc<IniFields<Rc<ShipAiPersonalityTrailUse>>> {
        PERSONALITY_BLOCKS_TRAIL_FIELDS.with(Clone::clone)
    }
    fn initial_strafe_fields() -> Rc<IniFields<Rc<ShipAiPersonalityStrafeUse>>> {
        IniFields::<Rc<ShipAiPersonalityStrafeUse>>::new()
            .with("strafe_run_away_distance", |block, ini| {
                block.strafe_run_away_distance.set(ini.get_float(0))
            })
            .with("strafe_attack_throttle", |block, ini| {
                block.strafe_attack_throttle.set(ini.get_float(0))
            })
            .with("strafe_turn_throttle", |block, ini| {
                block.strafe_turn_throttle.set(ini.get_float(0))
            })
    }
    fn strafe_fields() -> Rc<IniFields<Rc<ShipAiPersonalityStrafeUse>>> {
        PERSONALITY_BLOCKS_STRAFE_FIELDS.with(Clone::clone)
    }
    fn initial_engine_kill_fields() -> Rc<IniFields<Rc<ShipAiPersonalityEngineKillUse>>> {
        IniFields::<Rc<ShipAiPersonalityEngineKillUse>>::new()
            .with("engine_kill_search_time", |block, ini| {
                block.engine_kill_search_time.set(ini.get_float(0))
            })
            .with("engine_kill_face_time", |block, ini| {
                block.engine_kill_face_time.set(ini.get_float(0))
            })
            .with("engine_kill_use_afterburner", |block, ini| {
                block.engine_kill_use_afterburner.set(Self::read_bool(ini))
            })
            .with("engine_kill_afterburner_time", |block, ini| {
                block.engine_kill_afterburner_time.set(ini.get_float(0))
            })
            .with("engine_kill_max_target_distance", |block, ini| {
                block.engine_kill_max_target_distance.set(ini.get_float(0))
            })
    }
    fn engine_kill_fields() -> Rc<IniFields<Rc<ShipAiPersonalityEngineKillUse>>> {
        PERSONALITY_BLOCKS_ENGINE_KILL_FIELDS.with(Clone::clone)
    }
    fn initial_repair_fields() -> Rc<IniFields<Rc<ShipAiPersonalityRepairUse>>> {
        IniFields::<Rc<ShipAiPersonalityRepairUse>>::new()
            .with("use_shield_repair_pre_delay", |block, ini| {
                block.use_shield_repair_pre_delay.set(ini.get_float(0))
            })
            .with("use_shield_repair_post_delay", |block, ini| {
                block.use_shield_repair_post_delay.set(ini.get_float(0))
            })
            .with("use_shield_repair_at_damage_percent", |block, ini| {
                block
                    .use_shield_repair_at_damage_percent
                    .set(ini.get_float(0))
            })
            .with("use_hull_repair_pre_delay", |block, ini| {
                block.use_hull_repair_pre_delay.set(ini.get_float(0))
            })
            .with("use_hull_repair_post_delay", |block, ini| {
                block.use_hull_repair_post_delay.set(ini.get_float(0))
            })
            .with("use_hull_repair_at_damage_percent", |block, ini| {
                block
                    .use_hull_repair_at_damage_percent
                    .set(ini.get_float(0))
            })
    }
    fn repair_fields() -> Rc<IniFields<Rc<ShipAiPersonalityRepairUse>>> {
        PERSONALITY_BLOCKS_REPAIR_FIELDS.with(Clone::clone)
    }
    fn initial_gun_fields() -> Rc<IniFields<Rc<ShipAiPersonalityGunUse>>> {
        IniFields::<Rc<ShipAiPersonalityGunUse>>::new()
            .with("gun_fire_interval_time", |block, ini| {
                block.gun_fire_interval_time.set(ini.get_float(0))
            })
            .with("gun_fire_interval_variance_percent", |block, ini| {
                block
                    .gun_fire_interval_variance_percent
                    .set(ini.get_float(0))
            })
            .with("gun_fire_burst_interval_time", |block, ini| {
                block.gun_fire_burst_interval_time.set(ini.get_float(0))
            })
            .with("gun_fire_burst_interval_variance_percent", |block, ini| {
                block
                    .gun_fire_burst_interval_variance_percent
                    .set(ini.get_float(0))
            })
            .with(
                "auto_turret_burst_interval_variance_percent",
                |block, ini| {
                    block
                        .auto_turret_burst_interval_variance_percent
                        .set(ini.get_float(0))
                },
            )
            .with("gun_fire_no_burst_interval_time", |block, ini| {
                block.gun_fire_no_burst_interval_time.set(ini.get_float(0))
            })
            .with("gun_fire_accuracy_cone_angle", |block, ini| {
                block
                    .gun_fire_accuracy_cone_angle
                    .set(Self::read_angle(ini))
            })
            .with("gun_fire_accuracy_power", |block, ini| {
                block.gun_fire_accuracy_power.set(ini.get_float(0))
            })
            .with("gun_fire_accuracy_power_npc", |block, ini| {
                block.gun_fire_accuracy_power_npc.set(ini.get_float(0))
            })
            .with("gun_target_point_switch_time", |block, ini| {
                block.gun_target_point_switch_time.set(ini.get_float(0))
            })
            .with("gun_range_threshold", |block, ini| {
                block.gun_range_threshold.set(ini.get_float(0))
            })
            .with("gun_range_threshold_variance_percent", |block, ini| {
                block
                    .gun_range_threshold_variance_percent
                    .set(ini.get_float(0))
            })
            .with("auto_turret_interval_time", |block, ini| {
                block.auto_turret_interval_time.set(ini.get_float(0))
            })
            .with("auto_turret_burst_interval_time", |block, ini| {
                block.auto_turret_burst_interval_time.set(ini.get_float(0))
            })
            .with("auto_turret_no_burst_interval_time", |block, ini| {
                block
                    .auto_turret_no_burst_interval_time
                    .set(ini.get_float(0))
            })
            .with("fire_style", |block, ini| {
                let mut style = FireStyle::Single;
                Self::with_fire_styles(|names| {
                    Archetype::find_name(&names.borrow(), Some(&ini.value()), &mut style)
                });
                block.fire_style.set(style);
            })
    }
    fn gun_fields() -> Rc<IniFields<Rc<ShipAiPersonalityGunUse>>> {
        PERSONALITY_BLOCKS_GUN_FIELDS.with(Clone::clone)
    }
    fn initial_mine_fields() -> Rc<IniFields<Rc<ShipAiPersonalityMineUse>>> {
        IniFields::<Rc<ShipAiPersonalityMineUse>>::new()
            .with("mine_launch_cone_angle", |block, ini| {
                block.mine_launch_cone_angle.set(Self::read_angle(ini))
            })
            .with("mine_launch_range", |block, ini| {
                block.mine_launch_range.set(ini.get_float(0))
            })
    }
    fn mine_fields() -> Rc<IniFields<Rc<ShipAiPersonalityMineUse>>> {
        PERSONALITY_BLOCKS_MINE_FIELDS.with(Clone::clone)
    }
    fn initial_missile_fields() -> Rc<IniFields<Rc<ShipAiPersonalityMissileUse>>> {
        IniFields::<Rc<ShipAiPersonalityMissileUse>>::new()
            .with("missile_launch_range", |block, ini| {
                block.missile_launch_range.set(ini.get_float(0))
            })
            .with("missile_launch_interval_time", |block, ini| {
                block.missile_launch_interval_time.set(ini.get_float(0))
            })
            .with("missile_launch_interval_variance_percent", |block, ini| {
                block
                    .missile_launch_interval_variance_percent
                    .set(ini.get_float(0))
            })
            .with("missile_launch_cone_angle", |block, ini| {
                block.missile_launch_cone_angle.set(Self::read_angle(ini))
            })
            .with("anti_cruise_missile_min_distance", |block, ini| {
                block.anti_cruise_missile_min_distance.set(ini.get_float(0))
            })
            .with("anti_cruise_missile_max_distance", |block, ini| {
                block.anti_cruise_missile_max_distance.set(ini.get_float(0))
            })
            .with("anti_cruise_missile_pre_fire_delay", |block, ini| {
                block
                    .anti_cruise_missile_pre_fire_delay
                    .set(ini.get_float(0))
            })
            .with("anti_cruise_missile_interval_time", |block, ini| {
                block
                    .anti_cruise_missile_interval_time
                    .set(ini.get_float(0))
            })
    }
    fn missile_fields() -> Rc<IniFields<Rc<ShipAiPersonalityMissileUse>>> {
        PERSONALITY_BLOCKS_MISSILE_FIELDS.with(Clone::clone)
    }
    fn initial_damage_reaction_fields() -> Rc<IniFields<Rc<ShipAiPersonalityDamageReactionSettings>>>
    {
        IniFields::<Rc<ShipAiPersonalityDamageReactionSettings>>::new()
            .with("evade_break_damage_trigger_percent", |block, ini| {
                block
                    .evade_break_damage_trigger_percent
                    .set(ini.get_float(0))
            })
            .with("evade_dodge_more_damage_trigger_percent", |block, ini| {
                block
                    .evade_dodge_more_damage_trigger_percent
                    .set(ini.get_float(0))
            })
            .with("drop_mines_damage_trigger_percent", |block, ini| {
                block
                    .drop_mines_damage_trigger_percent
                    .set(ini.get_float(0))
            })
            .with("drop_mines_damage_trigger_time", |block, ini| {
                block.drop_mines_damage_trigger_time.set(ini.get_float(0))
            })
            .with("engine_kill_face_damage_trigger_percent", |block, ini| {
                block
                    .engine_kill_face_damage_trigger_percent
                    .set(ini.get_float(0))
            })
            .with("engine_kill_face_damage_trigger_time", |block, ini| {
                block
                    .engine_kill_face_damage_trigger_time
                    .set(ini.get_float(0))
            })
            .with("roll_damage_trigger_percent", |block, ini| {
                block.roll_damage_trigger_percent.set(ini.get_float(0))
            })
            .with("roll_damage_trigger_time", |block, ini| {
                block.roll_damage_trigger_time.set(ini.get_float(0))
            })
            .with("afterburner_damage_trigger_percent", |block, ini| {
                block
                    .afterburner_damage_trigger_percent
                    .set(ini.get_float(0))
            })
            .with("afterburner_damage_trigger_time", |block, ini| {
                block.afterburner_damage_trigger_time.set(ini.get_float(0))
            })
            .with("brake_reverse_damage_trigger_percent", |block, ini| {
                block
                    .brake_reverse_damage_trigger_percent
                    .set(ini.get_float(0))
            })
            .with("fire_guns_damage_trigger_percent", |block, ini| {
                block.fire_guns_damage_trigger_percent.set(ini.get_float(0))
            })
            .with("fire_guns_damage_trigger_time", |block, ini| {
                block.fire_guns_damage_trigger_time.set(ini.get_float(0))
            })
            .with("fire_missiles_damage_trigger_percent", |block, ini| {
                block
                    .fire_missiles_damage_trigger_percent
                    .set(ini.get_float(0))
            })
            .with("fire_missiles_damage_trigger_time", |block, ini| {
                block
                    .fire_missiles_damage_trigger_time
                    .set(ini.get_float(0))
            })
    }
    fn damage_reaction_fields() -> Rc<IniFields<Rc<ShipAiPersonalityDamageReactionSettings>>> {
        PERSONALITY_BLOCKS_DAMAGE_REACTION_FIELDS.with(Clone::clone)
    }
    fn initial_missile_reaction_fields()
    -> Rc<IniFields<Rc<ShipAiPersonalityMissileReactionSettings>>> {
        IniFields::<Rc<ShipAiPersonalityMissileReactionSettings>>::new()
            .with("evade_missile_distance", |block, ini| {
                block.evade_missile_distance.set(ini.get_float(0))
            })
            .with("evade_break_missile_reaction_time", |block, ini| {
                block
                    .evade_break_missile_reaction_time
                    .set(ini.get_float(0))
            })
            .with("evade_slide_missile_reaction_time", |block, ini| {
                block
                    .evade_slide_missile_reaction_time
                    .set(ini.get_float(0))
            })
            .with("evade_afterburn_missile_reaction_time", |block, ini| {
                block
                    .evade_afterburn_missile_reaction_time
                    .set(ini.get_float(0))
            })
    }
    fn missile_reaction_fields() -> Rc<IniFields<Rc<ShipAiPersonalityMissileReactionSettings>>> {
        PERSONALITY_BLOCKS_MISSILE_REACTION_FIELDS.with(Clone::clone)
    }
    fn initial_countermeasure_fields() -> Rc<IniFields<Rc<ShipAiPersonalityCountermeasureUse>>> {
        IniFields::<Rc<ShipAiPersonalityCountermeasureUse>>::new()
            .with("countermeasure_active_time", |block, ini| {
                block.countermeasure_active_time.set(ini.get_float(0))
            })
            .with("countermeasure_unactive_time", |block, ini| {
                block.countermeasure_unactive_time.set(ini.get_float(0))
            })
    }
    fn countermeasure_fields() -> Rc<IniFields<Rc<ShipAiPersonalityCountermeasureUse>>> {
        PERSONALITY_BLOCKS_COUNTERMEASURE_FIELDS.with(Clone::clone)
    }
    fn initial_formation_fields() -> Rc<IniFields<Rc<ShipAiPersonalityFormationUse>>> {
        IniFields::<Rc<ShipAiPersonalityFormationUse>>::new()
            .with("force_attack_formation_active_time", |block, ini| {
                block
                    .force_attack_formation_active_time
                    .set(ini.get_float(0))
            })
            .with("force_attack_formation_unactive_time", |block, ini| {
                block
                    .force_attack_formation_unactive_time
                    .set(ini.get_float(0))
            })
            .with("break_formation_damage_trigger_percent", |block, ini| {
                block
                    .break_formation_damage_trigger_percent
                    .set(ini.get_float(0))
            })
            .with("break_formation_damage_trigger_time", |block, ini| {
                block
                    .break_formation_damage_trigger_time
                    .set(ini.get_float(0))
            })
            .with(
                "break_apart_formation_damage_trigger_percent",
                |block, ini| {
                    block
                        .break_apart_formation_damage_trigger_percent
                        .set(ini.get_float(0))
                },
            )
            .with("break_apart_formation_damage_trigger_time", |block, ini| {
                block
                    .break_apart_formation_damage_trigger_time
                    .set(ini.get_float(0))
            })
            .with("break_formation_missile_reaction_time", |block, ini| {
                block
                    .break_formation_missile_reaction_time
                    .set(ini.get_float(0))
            })
            .with(
                "break_apart_formation_missile_reaction_time",
                |block, ini| {
                    block
                        .break_apart_formation_missile_reaction_time
                        .set(ini.get_float(0))
                },
            )
            .with("break_apart_formation_on_buzz_head_toward", |block, ini| {
                block
                    .break_apart_formation_on_buzz_head_toward
                    .set(Self::read_bool(ini))
            })
            .with("break_formation_on_buzz_head_toward_time", |block, ini| {
                block
                    .break_formation_on_buzz_head_toward_time
                    .set(ini.get_float(0))
            })
            .with("regroup_formation_on_buzz_head_toward", |block, ini| {
                block
                    .regroup_formation_on_buzz_head_toward
                    .set(Self::read_bool(ini))
            })
            .with("break_apart_formation_on_buzz_pass_by", |block, ini| {
                block
                    .break_apart_formation_on_buzz_pass_by
                    .set(Self::read_bool(ini))
            })
            .with("break_formation_on_buzz_pass_by_time", |block, ini| {
                block
                    .break_formation_on_buzz_pass_by_time
                    .set(ini.get_float(0))
            })
            .with("regroup_formation_on_buzz_pass_by", |block, ini| {
                block
                    .regroup_formation_on_buzz_pass_by
                    .set(Self::read_bool(ini))
            })
            .with("break_apart_formation_on_evade_dodge", |block, ini| {
                block
                    .break_apart_formation_on_evade_dodge
                    .set(Self::read_bool(ini))
            })
            .with("break_formation_on_evade_dodge_time", |block, ini| {
                block
                    .break_formation_on_evade_dodge_time
                    .set(ini.get_float(0))
            })
            .with("regroup_formation_on_evade_dodge", |block, ini| {
                block
                    .regroup_formation_on_evade_dodge
                    .set(Self::read_bool(ini))
            })
            .with("break_apart_formation_on_evade_break", |block, ini| {
                block
                    .break_apart_formation_on_evade_break
                    .set(Self::read_bool(ini))
            })
            .with("break_formation_on_evade_break_time", |block, ini| {
                block
                    .break_formation_on_evade_break_time
                    .set(ini.get_float(0))
            })
            .with("regroup_formation_on_evade_break", |block, ini| {
                block
                    .regroup_formation_on_evade_break
                    .set(Self::read_bool(ini))
            })
            .with("formation_exit_mode", |block, ini| {
                let mut mode = block.formation_exit_mode.get();
                Self::with_formation_exit_modes(|names| {
                    Archetype::find_name(&names.borrow(), Some(&ini.value()), &mut mode)
                });
                block.formation_exit_mode.set(mode);
            })
            .with(
                "formation_exit_top_turn_break_away_throttle",
                |block, ini| {
                    block
                        .formation_exit_top_turn_break_away_throttle
                        .set(ini.get_float(0))
                },
            )
            .with("formation_exit_roll_outrun_throttle", |block, ini| {
                block
                    .formation_exit_roll_outrun_throttle
                    .set(ini.get_float(0))
            })
            .with("formation_exit_max_time", |block, ini| {
                block.formation_exit_max_time.set(ini.get_float(0))
            })
            .with("leader_makes_me_tougher", |block, ini| {
                block.leader_makes_me_tougher.set(Self::read_bool(ini))
            })
    }
    fn formation_fields() -> Rc<IniFields<Rc<ShipAiPersonalityFormationUse>>> {
        PERSONALITY_BLOCKS_FORMATION_FIELDS.with(Clone::clone)
    }
    fn initial_job_fields() -> Rc<IniFields<Rc<ShipAiPersonalityJobSettings>>> {
        IniFields::<Rc<ShipAiPersonalityJobSettings>>::new()
            .with("loot_preference", |block, ini| {
                block
                    .loot_preference
                    .set(Self::read_loot_preference(&ini.value()))
            })
            .with("loot_flee_threshold", |block, ini| {
                block.loot_flee_threshold.set(Self::read_toughness(ini))
            })
            .with("flee_scene_threat_style", |block, ini| {
                block.flee_scene_threat_style.set(Self::read_toughness(ini))
            })
            .with("flee_when_hull_damaged_percent", |block, ini| {
                block.flee_when_hull_damaged_percent.set(ini.get_float(0))
            })
            .with("flee_when_leader_flees_style", |block, ini| {
                block.flee_when_leader_flees_style.set(Self::read_bool(ini))
            })
            .with("flee_no_weapons_style", |block, ini| {
                block.flee_no_weapons_style.set(Self::read_bool(ini))
            })
            .with("scene_toughness_threshold", |block, ini| {
                block
                    .scene_toughness_threshold
                    .set(Self::read_toughness(ini))
            })
            .with("wait_for_leader_target", |block, ini| {
                block.wait_for_leader_target.set(Self::read_bool(ini))
            })
            .with("maximum_leader_target_distance", |block, ini| {
                block.maximum_leader_target_distance.set(ini.get_float(0))
            })
            .with("attack_order", |block, ini| {
                Self::read_attack_order(block, &ini.value())
            })
            .with("attack_subtarget_order", |block, ini| {
                Self::read_attack_subtarget_order(block, &ini.value())
            })
            .with("field_targeting", |block, ini| {
                let mut targeting = FieldTargeting::LowDensity;
                Self::with_field_targetings(|names| {
                    Archetype::find_name(&names.borrow(), Some(&ini.value()), &mut targeting)
                });
                block.field_targeting.set(targeting);
            })
            .with("force_attack_formation", |block, ini| {
                block.force_attack_formation.set(Self::read_bool(ini));
                block.force_attack_formation_used.set(true);
            })
            .with("allow_player_targeting", |block, ini| {
                block.allow_player_targeting.set(Self::read_bool(ini))
            })
    }
    fn job_fields() -> Rc<IniFields<Rc<ShipAiPersonalityJobSettings>>> {
        PERSONALITY_BLOCKS_JOB_FIELDS.with(Clone::clone)
    }
    pub fn with_directions<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<PickedDirection>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_DIRECTIONS.with(f)
    }
    pub fn with_evade_dodge_styles<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<DodgeStyle>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_EVADE_DODGE_STYLES.with(f)
    }
    pub fn with_evade_break_styles<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<BreakAwayStyle>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_EVADE_BREAK_STYLES.with(f)
    }
    pub fn with_buzz_head_toward_styles<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<HeadTowardStyle>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_BUZZ_HEAD_TOWARD_STYLES.with(f)
    }
    pub fn with_buzz_pass_by_styles<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<PassByStyle>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_BUZZ_PASS_BY_STYLES.with(f)
    }
    pub fn with_formation_exit_modes<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<FormationExitMode>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_FORMATION_EXIT_MODES.with(f)
    }
    pub fn with_fire_styles<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<FireStyle>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_FIRE_STYLES.with(f)
    }
    pub fn with_toughnesses<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<ShipAiPersonalityToughnessType>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_TOUGHNESSES.with(f)
    }
    pub fn with_field_targetings<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<FieldTargeting>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_FIELD_TARGETINGS.with(f)
    }
    pub fn with_attack_targets<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<AttackTarget>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_ATTACK_TARGETS.with(f)
    }
    pub fn with_sub_targets<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<AttackSubtarget>>>>) -> R,
    ) -> R {
        PERSONALITY_BLOCKS_SUB_TARGETS.with(f)
    }
    pub fn read_evade_dodge_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityEvadeDodgeUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::evade_dodge_fields(), block, nickname)
    }
    pub fn read_evade_break_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityEvadeBreakUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::evade_break_fields(), block, nickname)
    }
    pub fn read_buzz_head_toward_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityBuzzHeadTowardUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::buzz_head_toward_fields(), block, nickname)
    }
    pub fn read_buzz_pass_by_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityBuzzPassByUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::buzz_pass_by_fields(), block, nickname)
    }
    pub fn read_trail_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityTrailUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::trail_fields(), block, nickname)
    }
    pub fn read_strafe_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityStrafeUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::strafe_fields(), block, nickname)
    }
    pub fn read_engine_kill_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityEngineKillUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::engine_kill_fields(), block, nickname)
    }
    pub fn read_repair_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityRepairUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::repair_fields(), block, nickname)
    }
    pub fn read_gun_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityGunUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::gun_fields(), block, nickname)
    }
    pub fn read_mine_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityMineUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::mine_fields(), block, nickname)
    }
    pub fn read_missile_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityMissileUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::missile_fields(), block, nickname)
    }
    pub fn read_damage_reaction_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityDamageReactionSettings>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::damage_reaction_fields(), block, nickname)
    }
    pub fn read_missile_reaction_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityMissileReactionSettings>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::missile_reaction_fields(), block, nickname)
    }
    pub fn read_countermeasure_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityCountermeasureUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::countermeasure_fields(), block, nickname)
    }
    pub fn read_formation_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityFormationUse>,
        nickname: &mut IdString,
    ) {
        Self::read_block(ini, &Self::formation_fields(), block, nickname)
    }
    fn read_block<T: 'static>(
        ini: &mut IniReader,
        fields: &Rc<IniFields<T>>,
        block: &T,
        nickname: &mut IdString,
    ) {
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname.id = NicknameId::create(Some(&ini.value()));
            } else {
                fields.read(ini, block);
            }
        }
    }
    pub fn read_job_block(
        ini: &mut IniReader,
        block: &Rc<ShipAiPersonalityJobSettings>,
        nickname: &mut IdString,
    ) {
        let mut attack_preference_count = 0;
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname.id = NicknameId::create(Some(&ini.value()));
            } else if ini.is_value("attack_preference") {
                Self::read_attack_preference(block, ini, attack_preference_count);
                attack_preference_count += 1;
            } else {
                Self::job_fields().read(ini, block);
            }
        }
    }
    fn initial_directions() -> Vec<Rc<ArchetypeNameValue<PickedDirection>>> {
        vec![
            ArchetypeNameValue::new_value(Some("LEFT"), PickedDirection::Left),
            ArchetypeNameValue::new_value(Some("RIGHT"), PickedDirection::Right),
            ArchetypeNameValue::new_value(Some("UP"), PickedDirection::Up),
            ArchetypeNameValue::new_value(Some("DOWN"), PickedDirection::Down),
        ]
    }
    fn initial_evade_dodge_styles() -> Vec<Rc<ArchetypeNameValue<DodgeStyle>>> {
        vec![
            ArchetypeNameValue::new_value(Some("WAGGLE"), DodgeStyle::Waggle),
            ArchetypeNameValue::new_value(Some("WAGGLE_RANDOM"), DodgeStyle::RandomTurn),
            ArchetypeNameValue::new_value(Some("SLIDE"), DodgeStyle::Slide),
            ArchetypeNameValue::new_value(Some("CORKSCREW"), DodgeStyle::Corkscrew),
        ]
    }
    fn initial_evade_break_styles() -> Vec<Rc<ArchetypeNameValue<BreakAwayStyle>>> {
        vec![
            ArchetypeNameValue::new_value(Some("SIDEWAYS"), BreakAwayStyle::Sideways),
            ArchetypeNameValue::new_value(Some("OUTRUN"), BreakAwayStyle::Outrun),
            ArchetypeNameValue::new_value(Some("REVERSE"), BreakAwayStyle::Reverse),
        ]
    }
    fn initial_buzz_head_toward_styles() -> Vec<Rc<ArchetypeNameValue<HeadTowardStyle>>> {
        vec![
            ArchetypeNameValue::new_value(Some("STRAIGHT_TO"), HeadTowardStyle::Straight),
            ArchetypeNameValue::new_value(Some("SLIDE"), HeadTowardStyle::Slide),
            ArchetypeNameValue::new_value(Some("WAGGLE"), HeadTowardStyle::Waggle),
        ]
    }
    fn initial_buzz_pass_by_styles() -> Vec<Rc<ArchetypeNameValue<PassByStyle>>> {
        vec![
            ArchetypeNameValue::new_value(Some("STRAIGHT_BY"), PassByStyle::FlyStraight),
            ArchetypeNameValue::new_value(Some("BREAK_AWAY"), PassByStyle::BreakAway),
            ArchetypeNameValue::new_value(Some("ENGINE_KILL"), PassByStyle::EngineKill),
        ]
    }
    fn initial_formation_exit_modes() -> Vec<Rc<ArchetypeNameValue<FormationExitMode>>> {
        vec![
            ArchetypeNameValue::new_value(
                Some("BREAK_AWAY_FROM_CENTER"),
                FormationExitMode::BreakAwayFromCenter,
            ),
            ArchetypeNameValue::new_value(
                Some("BREAK_AWAY_FROM_CENTER_AFTERBURNER"),
                FormationExitMode::BreakAwayFromCenterAfterburner,
            ),
            ArchetypeNameValue::new_value(Some("BRAKE_REVERSE"), FormationExitMode::BrakeReverse),
            ArchetypeNameValue::new_value(Some("OUTRUN"), FormationExitMode::Outrun),
            ArchetypeNameValue::new_value(Some("NOTHING"), FormationExitMode::Nothing),
        ]
    }
    fn initial_fire_styles() -> Vec<Rc<ArchetypeNameValue<FireStyle>>> {
        vec![
            ArchetypeNameValue::new_value(Some("MULTIPLE"), FireStyle::Multiple),
            ArchetypeNameValue::new_value(Some("SINGLE"), FireStyle::Single),
        ]
    }
    fn initial_toughnesses() -> Vec<Rc<ArchetypeNameValue<ShipAiPersonalityToughnessType>>> {
        vec![
            ArchetypeNameValue::new_value(Some("EASIEST"), ShipAiPersonalityToughnessType::Easiest),
            ArchetypeNameValue::new_value(Some("EASY"), ShipAiPersonalityToughnessType::Easy),
            ArchetypeNameValue::new_value(Some("EQUAL"), ShipAiPersonalityToughnessType::Equal),
            ArchetypeNameValue::new_value(Some("HARD"), ShipAiPersonalityToughnessType::Hard),
            ArchetypeNameValue::new_value(Some("HARDEST"), ShipAiPersonalityToughnessType::Hardest),
        ]
    }
    fn initial_field_targetings() -> Vec<Rc<ArchetypeNameValue<FieldTargeting>>> {
        vec![
            ArchetypeNameValue::new_value(Some("NEVER"), FieldTargeting::Never),
            ArchetypeNameValue::new_value(Some("LOW_DENSITY"), FieldTargeting::LowDensity),
            ArchetypeNameValue::new_value(Some("HIGH_DENSITY"), FieldTargeting::HighDensity),
            ArchetypeNameValue::new_value(Some("ALWAYS"), FieldTargeting::Always),
        ]
    }
    fn initial_attack_targets() -> Vec<Rc<ArchetypeNameValue<AttackTarget>>> {
        vec![
            ArchetypeNameValue::new_value(Some("FIGHTER"), AttackTarget::Fighter),
            ArchetypeNameValue::new_value(Some("FREIGHTER"), AttackTarget::Freighter),
            ArchetypeNameValue::new_value(Some("TRANSPORT"), AttackTarget::Transport),
            ArchetypeNameValue::new_value(Some("GUNBOAT"), AttackTarget::Gunboat),
            ArchetypeNameValue::new_value(Some("CRUISER"), AttackTarget::Cruiser),
            ArchetypeNameValue::new_value(Some("CAPITAL"), AttackTarget::Capital),
            ArchetypeNameValue::new_value(Some("TRADELANE"), AttackTarget::Tradelane),
            ArchetypeNameValue::new_value(Some("JUMPGATE"), AttackTarget::JumpGate),
            ArchetypeNameValue::new_value(Some("WEAPONS_PLATFORM"), AttackTarget::WeaponsPlatform),
            ArchetypeNameValue::new_value(
                Some("DESTROYABLE_DEPOT"),
                AttackTarget::DestroyableDepot,
            ),
            ArchetypeNameValue::new_value(Some("SOLAR"), AttackTarget::Solar),
            ArchetypeNameValue::new_value(Some("ANYTHING"), AttackTarget::Anything),
        ]
    }
    fn initial_sub_targets() -> Vec<Rc<ArchetypeNameValue<AttackSubtarget>>> {
        vec![
            ArchetypeNameValue::new_value(Some("ANYTHING"), AttackSubtarget::Anything),
            ArchetypeNameValue::new_value(Some("GUNS"), AttackSubtarget::Guns),
            ArchetypeNameValue::new_value(Some("TURRETS"), AttackSubtarget::Turrets),
            ArchetypeNameValue::new_value(Some("LAUNCHERS"), AttackSubtarget::Launchers),
            ArchetypeNameValue::new_value(Some("TOWERS"), AttackSubtarget::Towers),
            ArchetypeNameValue::new_value(Some("ENGINES"), AttackSubtarget::Engines),
            ArchetypeNameValue::new_value(Some("HULL"), AttackSubtarget::Hull),
        ]
    }
    pub fn string_to_bool(value: Option<&str>) -> bool {
        !value.is_some_and(|value| eq_ignore_case(value, "FALSE"))
    }
    pub fn read_bool(ini: &mut IniReader) -> bool {
        Self::string_to_bool(Some(&ini.value()))
    }
    pub fn read_angle(ini: &mut IniReader) -> f32 {
        ini.get_float(0) * MathConstants::DEGREES_TO_RADIANS
    }
    fn read_weight<T: Clone + Default + 'static>(
        ini: &mut IniReader,
        names: &[Rc<ArchetypeNameValue<T>>],
    ) -> Option<(T, f32)> {
        let mut choice = T::default();
        if Archetype::find_name(names, Some(&ini.get_string(0)), &mut choice) {
            Some((choice, ini.get_float(1)))
        } else {
            None
        }
    }
    pub fn read_toughness(ini: &mut IniReader) -> ShipAiPersonalityToughnessType {
        let mut toughness = ShipAiPersonalityToughnessType::Equal;
        Self::with_toughnesses(|names| {
            Archetype::find_name(&names.borrow(), Some(&ini.value()), &mut toughness)
        });
        toughness
    }
    pub fn split_list(value: &str) -> Vec<String> {
        value
            .split([' ', ',', '\t', '\n'])
            .filter(|token| !token.is_empty())
            .map(str::to_string)
            .collect()
    }
    pub fn read_attack_order(block: &Rc<ShipAiPersonalityJobSettings>, value: &str) {
        let end_index = (block.attack_orders.borrow().len() as i32 - 1) as u32;
        let mut count: u32 = 0;
        for token in Self::split_list(value) {
            if count >= end_index {
                break;
            }
            let mut r#type = AttackTarget::default();
            if Self::with_attack_targets(|names| {
                Archetype::find_name(&names.borrow(), Some(&token), &mut r#type)
            }) {
                let mut orders = block.attack_orders.borrow_mut();
                orders[count as usize].r#type = r#type;
                orders[count as usize].distance = 5000.0;
                orders[count as usize].weapons = AttackWeapons::all();
                count += 1;
            }
        }
        block.attack_orders.borrow_mut()[count as usize].r#type = AttackTarget::End;
    }
    pub fn read_attack_preference(
        block: &Rc<ShipAiPersonalityJobSettings>,
        ini: &mut IniReader,
        index: i32,
    ) {
        if index >= block.attack_orders.borrow().len() as i32 - 1 {
            return;
        }
        let mut r#type = AttackTarget::default();
        if Self::with_attack_targets(|names| {
            Archetype::find_name(&names.borrow(), Some(&ini.get_string(0)), &mut r#type)
        }) {
            let distance = ini.get_float(1);
            let weapons = ini.get_string(2);
            let mut orders = block.attack_orders.borrow_mut();
            let order = &mut orders[index as usize];
            order.r#type = r#type;
            order.distance = distance;
            order.weapons = AttackWeapons::new(
                find_ignore_case(&weapons, "GUNS").is_some(),
                find_ignore_case(&weapons, "GUIDED").is_some(),
                find_ignore_case(&weapons, "UNGUIDED").is_some(),
                find_ignore_case(&weapons, "TORPEDO").is_some(),
            );
        }
        block.attack_orders.borrow_mut()[(index + 1) as usize].r#type = AttackTarget::End;
    }
    pub fn read_attack_subtarget_order(block: &Rc<ShipAiPersonalityJobSettings>, value: &str) {
        let end_index = (block.attack_subtarget_order.borrow().len() as i32 - 1) as u32;
        let mut count: u32 = 0;
        for token in Self::split_list(value) {
            if count >= end_index {
                break;
            }
            let mut part = AttackSubtarget::default();
            if Self::with_sub_targets(|names| {
                Archetype::find_name(&names.borrow(), Some(&token), &mut part)
            }) {
                block.attack_subtarget_order.borrow_mut()[count as usize] = part;
                count += 1;
            }
        }
        block.attack_subtarget_order.borrow_mut()[count as usize] = AttackSubtarget::End;
    }
    pub fn read_loot_preference(value: &str) -> LootPreference {
        if value.contains("LT_ALL") {
            return LootPreference::all();
        }
        if value.contains("LT_NONE") {
            return LootPreference::none();
        }
        LootPreference::new(
            value.contains("LT_COMMODITIES"),
            value.contains("LT_EQUIPMENT"),
            value.contains("LT_POTIONS"),
        )
    }
}
