use crate::common::CensusScope;
use crate::common::CensusWriter;
use crate::common::CommConstants;
use crate::common::EngineConstants;
use crate::common::IdString;
use crate::common::IniReaderExtensionsTrait;
use crate::common::NicknameId;
use crate::common::PhysicsSystem;
use crate::common::RoomId;
use crate::common::ShieldConstants;
use crate::common::ThrusterConstants;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static GAME_CONSTANTS_CONSTANTS: RefCell<Vec<Rc<dyn GameConstantsConstant>>> = RefCell::new(GameConstants::initial_constants());
    static GAME_CONSTANTS_ENGINE_EQUIP_CONSTS: RefCell<Vec<Rc<dyn GameConstantsConstant>>> = RefCell::new(GameConstants::initial_engine_equip_consts());
    static GAME_CONSTANTS_SHIELD_EQUIP_CONSTS: RefCell<Vec<Rc<dyn GameConstantsConstant>>> = RefCell::new(GameConstants::initial_shield_equip_consts());
    static GAME_CONSTANTS_THRUSTER_EQUIP_CONSTS: RefCell<Vec<Rc<dyn GameConstantsConstant>>> = RefCell::new(GameConstants::initial_thruster_equip_consts());
    static GAME_CONSTANTS_PHYSYS_CONSTS: RefCell<Vec<Rc<dyn GameConstantsConstant>>> = RefCell::new(GameConstants::initial_physys_consts());
    static GAME_CONSTANTS_COMM_CONSTS: RefCell<Vec<Rc<dyn GameConstantsConstant>>> = RefCell::new(GameConstants::initial_comm_consts());
    static GAME_CONSTANTS_JETTISONED_CARGO_VELOCITY: Cell<f32> = const { Cell::new(10.0) };
    static GAME_CONSTANTS_LOOT_OWNER_SAFE_TIME: Cell<f32> = const { Cell::new(1.0) };
    static GAME_CONSTANTS_LOOT_UNSEEN_LIFE_TIME: Cell<f32> = const { Cell::new(60.0) };
    static GAME_CONSTANTS_LOOT_UNSEEN_RADIUS: Cell<f32> = const { Cell::new(2500.0) };
    static GAME_CONSTANTS_PLAYER_ATTACHED_EQUIPMENT_HIT_POINTS_SCALE: Cell<f32> = const { Cell::new(1.0) };
    static GAME_CONSTANTS_PLAYER_COLLISION_GROUP_HIT_POINTS_SCALE: Cell<f32> = const { Cell::new(1.0) };
    static GAME_CONSTANTS_COLLISION_DAMAGE_FACTOR: Cell<f32> = const { Cell::new(0.25) };
    static GAME_CONSTANTS_MAX_PLAYER_AMMO: Cell<i32> = const { Cell::new(50) };
    static GAME_CONSTANTS_MUZZLE_CONE_ANGLE: Cell<f32> = const { Cell::new(90.0) };
    static GAME_CONSTANTS_FIRE_FAILED_DELAY: Cell<f32> = const { Cell::new(1.0) };
    static GAME_CONSTANTS_FIRE_FAILED_SOUND: Cell<IdString> = Cell::new(IdString::new_name(Some("fire_dry")));
    static GAME_CONSTANTS_CARGO_JETTISONED_SOUND: Cell<IdString> = Cell::new(IdString::new_name(Some("cargo_jettison")));
    static GAME_CONSTANTS_MUSIC_CROSS_FADE_DELAY: Cell<f32> = const { Cell::new(30.0) };
    static GAME_CONSTANTS_DEATH_COMM_FUSE: Cell<IdString> = Cell::new(IdString::new_name(Some("death_comm")));
    static GAME_CONSTANTS_SPACEFLIGHT_LOCATION_ID: Cell<RoomId> = Cell::new(RoomId::new(NicknameId::create(Some("Spaceflight"))));
}

pub struct GameConstants;

fn variable<T: Copy + 'static>(get: fn() -> T, set: fn(T)) -> GameConstantsConstantVariable<T> {
    Rc::new(move |access: &mut dyn FnMut(&mut T)| {
        let mut value = get();
        access(&mut value);
        set(value);
    })
}

impl GameConstants {
    fn initial_constants() -> Vec<Rc<dyn GameConstantsConstant>> {
        vec![
            GameConstantsFloatConstant::new(
                "COLLISION_DAMAGE_FACTOR",
                &variable(
                    GameConstants::collision_damage_factor,
                    GameConstants::set_collision_damage_factor,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "LOOT_OWNER_SAFE_TIME",
                &variable(
                    GameConstants::loot_owner_safe_time,
                    GameConstants::set_loot_owner_safe_time,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "LOOT_UNSEEN_LIFE_TIME",
                &variable(
                    GameConstants::loot_unseen_life_time,
                    GameConstants::set_loot_unseen_life_time,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "LOOT_UNSEEN_RADIUS",
                &variable(
                    GameConstants::loot_unseen_radius,
                    GameConstants::set_loot_unseen_radius,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "MUSIC_CROSS_FADE_DELAY",
                &variable(
                    GameConstants::music_cross_fade_delay,
                    GameConstants::set_music_cross_fade_delay,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "JETTISONED_CARGO_VELOCITY",
                &variable(
                    GameConstants::jettisoned_cargo_velocity,
                    GameConstants::set_jettisoned_cargo_velocity,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsIdConstant::new(
                "SND_CARGO_JETTISONED",
                &variable(
                    GameConstants::cargo_jettisoned_sound,
                    GameConstants::set_cargo_jettisoned_sound,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "MUZZLE_CONE_ANGLE",
                &variable(
                    GameConstants::muzzle_cone_angle,
                    GameConstants::set_muzzle_cone_angle,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsIdConstant::new(
                "FIRE_FAILED_SOUND",
                &variable(
                    GameConstants::fire_failed_sound,
                    GameConstants::set_fire_failed_sound,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "FIRE_FAILED_DELAY",
                &variable(
                    GameConstants::fire_failed_delay,
                    GameConstants::set_fire_failed_delay,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "PLAYER_COLLISION_GROUP_HIT_PTS_SCALE",
                &variable(
                    GameConstants::player_collision_group_hit_points_scale,
                    GameConstants::set_player_collision_group_hit_points_scale,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE",
                &variable(
                    GameConstants::player_attached_equipment_hit_points_scale,
                    GameConstants::set_player_attached_equipment_hit_points_scale,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsIntConstant::new(
                "MAX_PLAYER_AMMO",
                &variable(
                    GameConstants::max_player_ammo,
                    GameConstants::set_max_player_ammo,
                ),
            ) as Rc<dyn GameConstantsConstant>,
        ]
    }
    fn initial_engine_equip_consts() -> Vec<Rc<dyn GameConstantsConstant>> {
        vec![
            GameConstantsFloatConstant::new(
                "CRUISING_SPEED",
                &variable(
                    EngineConstants::cruising_speed,
                    EngineConstants::set_cruising_speed,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "CRUISE_ACCEL_TIME",
                &variable(
                    EngineConstants::cruise_acceleration_time,
                    EngineConstants::set_cruise_acceleration_time,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "CRUISE_DRAG",
                &variable(
                    EngineConstants::cruise_drag,
                    EngineConstants::set_cruise_drag,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "CRUISE_DISRUPT_TIME",
                &variable(
                    EngineConstants::cruise_disrupt_time,
                    EngineConstants::set_cruise_disrupt_time,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "MAX_DELTA_FX_THROTTLE",
                &variable(
                    EngineConstants::max_delta_fx_throttle,
                    EngineConstants::set_max_delta_fx_throttle,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "MAX_ENGINE_FX_THROTTLE",
                &variable(
                    EngineConstants::max_engine_fx_throttle,
                    EngineConstants::set_max_engine_fx_throttle,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "THROTTLE_STEADY_TIME",
                &variable(
                    EngineConstants::throttle_steady_time,
                    EngineConstants::set_throttle_steady_time,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "THROTTLE_ATTEN_MOD_RANGE",
                &variable(
                    EngineConstants::throttle_attenuation_range,
                    EngineConstants::set_throttle_attenuation_range,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "DELTA_THROTTLE_ATTEN_MOD_CHANGING",
                &variable(
                    EngineConstants::delta_throttle_attenuation_changing,
                    EngineConstants::set_delta_throttle_attenuation_changing,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "DELTA_THROTTLE_ATTEN_MOD_STEADY",
                &variable(
                    EngineConstants::delta_throttle_attenuation_steady,
                    EngineConstants::set_delta_throttle_attenuation_steady,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "CRUISE_STEADY_TIME",
                &variable(
                    EngineConstants::cruise_steady_time,
                    EngineConstants::set_cruise_steady_time,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "DELTA_CRUISE_ATTEN_MOD_STEADY",
                &variable(
                    EngineConstants::delta_cruise_attenuation_steady,
                    EngineConstants::set_delta_cruise_attenuation_steady,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "CRUISE_ATTEN_MOD_RANGE",
                &variable(
                    EngineConstants::cruise_attenuation_range,
                    EngineConstants::set_cruise_attenuation_range,
                ),
            ) as Rc<dyn GameConstantsConstant>,
        ]
    }
    fn initial_shield_equip_consts() -> Vec<Rc<dyn GameConstantsConstant>> {
        vec![GameConstantsFloatConstant::new(
            "HULL_DAMAGE_FACTOR",
            &variable(
                ShieldConstants::hull_damage_factor,
                ShieldConstants::set_hull_damage_factor,
            ),
        ) as Rc<dyn GameConstantsConstant>]
    }
    fn initial_thruster_equip_consts() -> Vec<Rc<dyn GameConstantsConstant>> {
        vec![
            GameConstantsIdConstant::new(
                "INTERIOR_SOUND_NAME",
                &variable(
                    ThrusterConstants::interior_sound_name,
                    ThrusterConstants::set_interior_sound_name,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsIdConstant::new(
                "EXTERIOR_SOUND_NAME",
                &variable(
                    ThrusterConstants::exterior_sound_name,
                    ThrusterConstants::set_exterior_sound_name,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "MAX_VOLUME_FORCE",
                &variable(
                    ThrusterConstants::max_volume_force,
                    ThrusterConstants::set_max_volume_force,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "MIN_VOLUME_FORCE",
                &variable(
                    ThrusterConstants::min_volume_force,
                    ThrusterConstants::set_min_volume_force,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "INSIDE_CONE_ANGLE",
                &variable(
                    ThrusterConstants::inside_cone_angle,
                    ThrusterConstants::set_inside_cone_angle,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "OUTSIDE_CONE_ANGLE",
                &variable(
                    ThrusterConstants::outside_cone_angle,
                    ThrusterConstants::set_outside_cone_angle,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "OUTSIDE_CONE_ATTENUATION",
                &variable(
                    ThrusterConstants::outside_cone_attenuation,
                    ThrusterConstants::set_outside_cone_attenuation,
                ),
            ) as Rc<dyn GameConstantsConstant>,
        ]
    }
    fn initial_physys_consts() -> Vec<Rc<dyn GameConstantsConstant>> {
        vec![
            GameConstantsFloatConstant::new(
                "PHYSICAL_SIM_RATE",
                &variable(
                    PhysicsSystem::physical_simulation_rate,
                    PhysicsSystem::set_physical_simulation_rate,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsIntConstant::new(
                "MAX_SPAWNED_MINDIST_COUNT",
                &variable(
                    PhysicsSystem::max_spawned_min_distance_count,
                    PhysicsSystem::set_max_spawned_min_distance_count,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "ANOM_LIMITS_MAX_VELOCITY",
                &variable(
                    PhysicsSystem::anomaly_limits_max_velocity,
                    PhysicsSystem::set_anomaly_limits_max_velocity,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI",
                &variable(
                    PhysicsSystem::anomaly_limits_max_angular_velocity_per_psi,
                    PhysicsSystem::set_anomaly_limits_max_angular_velocity_per_psi,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsDoubleConstant::new(
                "MATERIAL_FRICTION",
                &variable(
                    PhysicsSystem::material_friction,
                    PhysicsSystem::set_material_friction,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsDoubleConstant::new(
                "MATERIAL_ELASTICITY",
                &variable(
                    PhysicsSystem::material_elasticity,
                    PhysicsSystem::set_material_elasticity,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsDoubleConstant::new(
                "MIN_TIME_BETWEEN_COLLISIONS",
                &variable(
                    PhysicsSystem::min_time_between_collisions,
                    PhysicsSystem::set_min_time_between_collisions,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_TIME_WORLD",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_time_world,
                    PhysicsSystem::set_range_manager_look_ahead_time_world,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_max_radius_world,
                    PhysicsSystem::set_range_manager_look_ahead_max_radius_world,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_min_distance_world,
                    PhysicsSystem::set_range_manager_look_ahead_min_distance_world,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_max_distance_world,
                    PhysicsSystem::set_range_manager_look_ahead_max_distance_world,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_min_seconds_world,
                    PhysicsSystem::set_range_manager_look_ahead_min_seconds_world,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_TIME_INTRA",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_time_intra,
                    PhysicsSystem::set_range_manager_look_ahead_time_intra,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_max_radius_intra,
                    PhysicsSystem::set_range_manager_look_ahead_max_radius_intra,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_min_distance_intra,
                    PhysicsSystem::set_range_manager_look_ahead_min_distance_intra,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_max_distance_intra,
                    PhysicsSystem::set_range_manager_look_ahead_max_distance_intra,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA",
                &variable(
                    PhysicsSystem::range_manager_look_ahead_min_seconds_intra,
                    PhysicsSystem::set_range_manager_look_ahead_min_seconds_intra,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "DEFAULT_LINEAR_DAMPING",
                &variable(
                    PhysicsSystem::default_linear_damping,
                    PhysicsSystem::set_default_linear_damping,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsVectorConstant::new(
                "DEFAULT_ANGULAR_DAMPING",
                &variable(
                    PhysicsSystem::default_angular_damping,
                    PhysicsSystem::set_default_angular_damping,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_CHILD_MASS",
                &variable(
                    PhysicsSystem::golem_child_mass,
                    PhysicsSystem::set_golem_child_mass,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_CHILD_LINEAR_DAMP",
                &variable(
                    PhysicsSystem::golem_child_linear_damping,
                    PhysicsSystem::set_golem_child_linear_damping,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsVectorConstant::new(
                "GOLEM_CHILD_ANGULAR_DAMP",
                &variable(
                    PhysicsSystem::golem_child_angular_damping,
                    PhysicsSystem::set_golem_child_angular_damping,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_MAX_DELTA_POSITION",
                &variable(
                    PhysicsSystem::golem_max_delta_position,
                    PhysicsSystem::set_golem_max_delta_position,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_DELTA_ORIENTATION",
                &variable(
                    PhysicsSystem::golem_delta_orientation,
                    PhysicsSystem::set_golem_delta_orientation,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsVectorConstant::new(
                "GOLEM_MAX_TRANSLATION_FORCE",
                &variable(
                    PhysicsSystem::golem_max_translation_force,
                    PhysicsSystem::set_golem_max_translation_force,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_MAX_TORQUE",
                &variable(
                    PhysicsSystem::golem_max_torque,
                    PhysicsSystem::set_golem_max_torque,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_FORCE_FACTOR",
                &variable(
                    PhysicsSystem::golem_force_factor,
                    PhysicsSystem::set_golem_force_factor,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_DAMP_FACTOR",
                &variable(
                    PhysicsSystem::golem_damp_factor,
                    PhysicsSystem::set_golem_damp_factor,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_TORQUE_FACTOR",
                &variable(
                    PhysicsSystem::golem_torque_factor,
                    PhysicsSystem::set_golem_torque_factor,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "GOLEM_ANGULAR_DAMP_FACTOR",
                &variable(
                    PhysicsSystem::golem_angular_damp_factor,
                    PhysicsSystem::set_golem_angular_damp_factor,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RC_MAX_DELTA_POSITION",
                &variable(
                    PhysicsSystem::remote_control_max_delta_position,
                    PhysicsSystem::set_remote_control_max_delta_position,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "RC_MAX_DELTA_ORIENTATION",
                &variable(
                    PhysicsSystem::remote_control_max_delta_orientation,
                    PhysicsSystem::set_remote_control_max_delta_orientation,
                ),
            ) as Rc<dyn GameConstantsConstant>,
        ]
    }
    fn initial_comm_consts() -> Vec<Rc<dyn GameConstantsConstant>> {
        vec![
            GameConstantsFloatConstant::new(
                "COMM_PLAYER_FAR_DIST",
                &variable(
                    CommConstants::player_far_distance,
                    CommConstants::set_player_far_distance,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "COMM_PLAYER_FAR_DIST_ATTEN",
                &variable(
                    CommConstants::player_far_distance_attenuation,
                    CommConstants::set_player_far_distance_attenuation,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "CHATTER_MAX_DIST",
                &variable(
                    CommConstants::chatter_max_distance,
                    CommConstants::set_chatter_max_distance,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "CHATTER_MAX_DIST_ATTEN",
                &variable(
                    CommConstants::chatter_max_distance_attenuation,
                    CommConstants::set_chatter_max_distance_attenuation,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "CHATTER_START_ATTEN",
                &variable(
                    CommConstants::chatter_start_attenuation,
                    CommConstants::set_chatter_start_attenuation,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsIntConstant::new(
                "COMM_CONFLICT_PRIORITY_CUTOFF",
                &variable(
                    CommConstants::conflict_priority_cutoff,
                    CommConstants::set_conflict_priority_cutoff,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "WALLA_MAX_DIST",
                &variable(
                    CommConstants::walla_max_distance,
                    CommConstants::set_walla_max_distance,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "WALLA_MAX_DIST_ATTEN",
                &variable(
                    CommConstants::walla_max_distance_attenuation,
                    CommConstants::set_walla_max_distance_attenuation,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsFloatConstant::new(
                "WALLA_START_ATTEN",
                &variable(
                    CommConstants::walla_start_attenuation,
                    CommConstants::set_walla_start_attenuation,
                ),
            ) as Rc<dyn GameConstantsConstant>,
            GameConstantsIntConstant::new(
                "WALLA_PRIORITY_CUTOFF",
                &variable(
                    CommConstants::walla_priority_cutoff,
                    CommConstants::set_walla_priority_cutoff,
                ),
            ) as Rc<dyn GameConstantsConstant>,
        ]
    }
    pub fn with_constants<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn GameConstantsConstant>>>) -> R,
    ) -> R {
        GAME_CONSTANTS_CONSTANTS.with(f)
    }
    pub fn with_engine_equip_consts<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn GameConstantsConstant>>>) -> R,
    ) -> R {
        GAME_CONSTANTS_ENGINE_EQUIP_CONSTS.with(f)
    }
    pub fn with_shield_equip_consts<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn GameConstantsConstant>>>) -> R,
    ) -> R {
        GAME_CONSTANTS_SHIELD_EQUIP_CONSTS.with(f)
    }
    pub fn with_thruster_equip_consts<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn GameConstantsConstant>>>) -> R,
    ) -> R {
        GAME_CONSTANTS_THRUSTER_EQUIP_CONSTS.with(f)
    }
    pub fn with_physys_consts<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn GameConstantsConstant>>>) -> R,
    ) -> R {
        GAME_CONSTANTS_PHYSYS_CONSTS.with(f)
    }
    pub fn with_comm_consts<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<dyn GameConstantsConstant>>>) -> R,
    ) -> R {
        GAME_CONSTANTS_COMM_CONSTS.with(f)
    }
    pub fn jettisoned_cargo_velocity() -> f32 {
        GAME_CONSTANTS_JETTISONED_CARGO_VELOCITY.with(Cell::get)
    }
    pub fn set_jettisoned_cargo_velocity(value: f32) {
        GAME_CONSTANTS_JETTISONED_CARGO_VELOCITY.with(|cell| cell.set(value));
    }
    pub fn loot_owner_safe_time() -> f32 {
        GAME_CONSTANTS_LOOT_OWNER_SAFE_TIME.with(Cell::get)
    }
    pub fn set_loot_owner_safe_time(value: f32) {
        GAME_CONSTANTS_LOOT_OWNER_SAFE_TIME.with(|cell| cell.set(value));
    }
    pub fn loot_unseen_life_time() -> f32 {
        GAME_CONSTANTS_LOOT_UNSEEN_LIFE_TIME.with(Cell::get)
    }
    pub fn set_loot_unseen_life_time(value: f32) {
        GAME_CONSTANTS_LOOT_UNSEEN_LIFE_TIME.with(|cell| cell.set(value));
    }
    pub fn loot_unseen_radius() -> f32 {
        GAME_CONSTANTS_LOOT_UNSEEN_RADIUS.with(Cell::get)
    }
    pub fn set_loot_unseen_radius(value: f32) {
        GAME_CONSTANTS_LOOT_UNSEEN_RADIUS.with(|cell| cell.set(value));
    }
    pub fn player_attached_equipment_hit_points_scale() -> f32 {
        GAME_CONSTANTS_PLAYER_ATTACHED_EQUIPMENT_HIT_POINTS_SCALE.with(Cell::get)
    }
    pub fn set_player_attached_equipment_hit_points_scale(value: f32) {
        GAME_CONSTANTS_PLAYER_ATTACHED_EQUIPMENT_HIT_POINTS_SCALE.with(|cell| cell.set(value));
    }
    pub fn player_collision_group_hit_points_scale() -> f32 {
        GAME_CONSTANTS_PLAYER_COLLISION_GROUP_HIT_POINTS_SCALE.with(Cell::get)
    }
    pub fn set_player_collision_group_hit_points_scale(value: f32) {
        GAME_CONSTANTS_PLAYER_COLLISION_GROUP_HIT_POINTS_SCALE.with(|cell| cell.set(value));
    }
    pub fn collision_damage_factor() -> f32 {
        GAME_CONSTANTS_COLLISION_DAMAGE_FACTOR.with(Cell::get)
    }
    pub fn set_collision_damage_factor(value: f32) {
        GAME_CONSTANTS_COLLISION_DAMAGE_FACTOR.with(|cell| cell.set(value));
    }
    pub fn max_player_ammo() -> i32 {
        GAME_CONSTANTS_MAX_PLAYER_AMMO.with(Cell::get)
    }
    pub fn set_max_player_ammo(value: i32) {
        GAME_CONSTANTS_MAX_PLAYER_AMMO.with(|cell| cell.set(value));
    }
    pub fn muzzle_cone_angle() -> f32 {
        GAME_CONSTANTS_MUZZLE_CONE_ANGLE.with(Cell::get)
    }
    pub fn set_muzzle_cone_angle(value: f32) {
        GAME_CONSTANTS_MUZZLE_CONE_ANGLE.with(|cell| cell.set(value));
    }
    pub fn fire_failed_delay() -> f32 {
        GAME_CONSTANTS_FIRE_FAILED_DELAY.with(Cell::get)
    }
    pub fn set_fire_failed_delay(value: f32) {
        GAME_CONSTANTS_FIRE_FAILED_DELAY.with(|cell| cell.set(value));
    }
    pub fn fire_failed_sound() -> IdString {
        GAME_CONSTANTS_FIRE_FAILED_SOUND.with(Cell::get)
    }
    pub fn set_fire_failed_sound(value: IdString) {
        GAME_CONSTANTS_FIRE_FAILED_SOUND.with(|cell| cell.set(value));
    }
    pub fn cargo_jettisoned_sound() -> IdString {
        GAME_CONSTANTS_CARGO_JETTISONED_SOUND.with(Cell::get)
    }
    pub fn set_cargo_jettisoned_sound(value: IdString) {
        GAME_CONSTANTS_CARGO_JETTISONED_SOUND.with(|cell| cell.set(value));
    }
    pub fn music_cross_fade_delay() -> f32 {
        GAME_CONSTANTS_MUSIC_CROSS_FADE_DELAY.with(Cell::get)
    }
    pub fn set_music_cross_fade_delay(value: f32) {
        GAME_CONSTANTS_MUSIC_CROSS_FADE_DELAY.with(|cell| cell.set(value));
    }
    pub fn death_comm_fuse() -> IdString {
        GAME_CONSTANTS_DEATH_COMM_FUSE.with(Cell::get)
    }
    pub fn set_death_comm_fuse(value: IdString) {
        GAME_CONSTANTS_DEATH_COMM_FUSE.with(|cell| cell.set(value));
    }
    pub fn spaceflight_location_id() -> RoomId {
        GAME_CONSTANTS_SPACEFLIGHT_LOCATION_ID.with(Cell::get)
    }
    pub fn set_spaceflight_location_id(value: RoomId) {
        GAME_CONSTANTS_SPACEFLIGHT_LOCATION_ID.with(|cell| cell.set(value));
    }
    pub fn read(file_name: Option<&str>) {
        let path = DataFolder::path(file_name.unwrap_or(""));
        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }
        while ini.read_header() {
            if ini.is_header("Constants") {
                GAME_CONSTANTS_CONSTANTS
                    .with(|table| GameConstants::read_block(&mut ini, &table.borrow()));
            } else if ini.is_header("EngineEquipConsts") {
                GAME_CONSTANTS_ENGINE_EQUIP_CONSTS
                    .with(|table| GameConstants::read_block(&mut ini, &table.borrow()));
            } else if ini.is_header("ShieldEquipConsts") {
                GAME_CONSTANTS_SHIELD_EQUIP_CONSTS
                    .with(|table| GameConstants::read_block(&mut ini, &table.borrow()));
            } else if ini.is_header("ThrusterEquipConsts") {
                GAME_CONSTANTS_THRUSTER_EQUIP_CONSTS
                    .with(|table| GameConstants::read_block(&mut ini, &table.borrow()));
            } else if ini.is_header("PhySysConsts") {
                GAME_CONSTANTS_PHYSYS_CONSTS
                    .with(|table| GameConstants::read_block(&mut ini, &table.borrow()));
            } else if ini.is_header("CommConsts") {
                GAME_CONSTANTS_COMM_CONSTS
                    .with(|table| GameConstants::read_block(&mut ini, &table.borrow()));
            }
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        GAME_CONSTANTS_CONSTANTS
            .with(|table| GameConstants::write_block_census(census, "Constants", &table.borrow()));
        GAME_CONSTANTS_ENGINE_EQUIP_CONSTS.with(|table| {
            GameConstants::write_block_census(census, "EngineEquipConsts", &table.borrow())
        });
        GAME_CONSTANTS_SHIELD_EQUIP_CONSTS.with(|table| {
            GameConstants::write_block_census(census, "ShieldEquipConsts", &table.borrow())
        });
        GAME_CONSTANTS_THRUSTER_EQUIP_CONSTS.with(|table| {
            GameConstants::write_block_census(census, "ThrusterEquipConsts", &table.borrow())
        });
        GAME_CONSTANTS_PHYSYS_CONSTS.with(|table| {
            GameConstants::write_block_census(census, "PhySysConsts", &table.borrow())
        });
        GAME_CONSTANTS_COMM_CONSTS
            .with(|table| GameConstants::write_block_census(census, "CommConsts", &table.borrow()));
    }
    pub fn read_block(ini: &mut IniReader, table: &[Rc<dyn GameConstantsConstant>]) {
        while ini.read_value() {
            let mut constant = None;
            for entry in table {
                if ini.is_value(&entry.game_constants_constant_base().name) {
                    constant = Some(entry.clone());
                    break;
                }
            }
            let Some(constant) = constant else {
                let is_constants = GAME_CONSTANTS_CONSTANTS
                    .with(|constants| std::ptr::eq(constants.borrow().as_ptr(), table.as_ptr()));
                if is_constants && (ini.is_value("TestValue") || ini.is_value("TestString")) {
                    continue;
                }
                Log::warning(&format!("Unknown Constant definition: {}", ini.line()));
                continue;
            };
            constant.read(ini);
        }
    }
    pub fn write_block_census(
        census: &Rc<CensusWriter>,
        block: &str,
        table: &[Rc<dyn GameConstantsConstant>],
    ) {
        let scope = CensusScope::new(census.clone(), block);
        for entry in table {
            entry.census(census);
        }
        drop(scope);
    }
}

pub type GameConstantsConstantVariable<T> = Rc<dyn Fn(&mut dyn FnMut(&mut T))>;

#[derive(Default)]
pub struct GameConstantsConstantBase {
    pub name: String,
}

impl GameConstantsConstantBase {
    pub fn new(name: &str) -> Self {
        Self {
            name: name.to_string(),
        }
    }
}

pub trait GameConstantsConstant: Any {
    fn game_constants_constant_base(&self) -> &GameConstantsConstantBase;
    fn game_constants_constant_rc(&self) -> Rc<dyn GameConstantsConstant>;
    fn read(&self, ini: &mut IniReader);
    fn census(&self, census: &Rc<CensusWriter>);
}

pub struct GameConstantsFloatConstant {
    pub this: Weak<Self>,
    pub base: GameConstantsConstantBase,
    variable: GameConstantsConstantVariable<f32>,
}

impl GameConstantsFloatConstant {
    pub fn new(name: &str, variable: &GameConstantsConstantVariable<f32>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameConstantsConstantBase::new(name),
            variable: variable.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GameConstantsConstant for GameConstantsFloatConstant {
    fn game_constants_constant_base(&self) -> &GameConstantsConstantBase {
        &self.base
    }
    fn game_constants_constant_rc(&self) -> Rc<dyn GameConstantsConstant> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let value = ini.get_number(0) as f32;
        (self.variable)(&mut |variable| *variable = value);
    }
    fn census(&self, census: &Rc<CensusWriter>) {
        let mut value = 0.0f32;
        (self.variable)(&mut |variable| value = *variable);
        census.real(Some(&self.base.name), value);
    }
}

pub struct GameConstantsDoubleConstant {
    pub this: Weak<Self>,
    pub base: GameConstantsConstantBase,
    variable: GameConstantsConstantVariable<f64>,
}

impl GameConstantsDoubleConstant {
    pub fn new(name: &str, variable: &GameConstantsConstantVariable<f64>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameConstantsConstantBase::new(name),
            variable: variable.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GameConstantsConstant for GameConstantsDoubleConstant {
    fn game_constants_constant_base(&self) -> &GameConstantsConstantBase {
        &self.base
    }
    fn game_constants_constant_rc(&self) -> Rc<dyn GameConstantsConstant> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let value = ini.get_number(0);
        (self.variable)(&mut |variable| *variable = value);
    }
    fn census(&self, census: &Rc<CensusWriter>) {
        let mut value = 0.0f64;
        (self.variable)(&mut |variable| value = *variable);
        census.double(Some(&self.base.name), value);
    }
}

pub struct GameConstantsIntConstant {
    pub this: Weak<Self>,
    pub base: GameConstantsConstantBase,
    variable: GameConstantsConstantVariable<i32>,
}

impl GameConstantsIntConstant {
    pub fn new(name: &str, variable: &GameConstantsConstantVariable<i32>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameConstantsConstantBase::new(name),
            variable: variable.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GameConstantsConstant for GameConstantsIntConstant {
    fn game_constants_constant_base(&self) -> &GameConstantsConstantBase {
        &self.base
    }
    fn game_constants_constant_rc(&self) -> Rc<dyn GameConstantsConstant> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let value = Numbers::truncate_to_int(ini.get_number(0));
        (self.variable)(&mut |variable| *variable = value);
    }
    fn census(&self, census: &Rc<CensusWriter>) {
        let mut value = 0i32;
        (self.variable)(&mut |variable| value = *variable);
        census.integer(Some(&self.base.name), value as i64);
    }
}

pub struct GameConstantsVectorConstant {
    pub this: Weak<Self>,
    pub base: GameConstantsConstantBase,
    variable: GameConstantsConstantVariable<Vector>,
}

impl GameConstantsVectorConstant {
    pub fn new(name: &str, variable: &GameConstantsConstantVariable<Vector>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameConstantsConstantBase::new(name),
            variable: variable.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GameConstantsConstant for GameConstantsVectorConstant {
    fn game_constants_constant_base(&self) -> &GameConstantsConstantBase {
        &self.base
    }
    fn game_constants_constant_rc(&self) -> Rc<dyn GameConstantsConstant> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        (self.variable)(&mut |vector| {
            vector.x = ini.get_number(0) as f32;
            vector.y = ini.get_number(1) as f32;
            vector.z = ini.get_number(2) as f32;
        });
    }
    fn census(&self, census: &Rc<CensusWriter>) {
        let mut value = Vector::default();
        (self.variable)(&mut |variable| value = *variable);
        census.vector(Some(&self.base.name), value);
    }
}

pub struct GameConstantsIdConstant {
    pub this: Weak<Self>,
    pub base: GameConstantsConstantBase,
    variable: GameConstantsConstantVariable<IdString>,
}

impl GameConstantsIdConstant {
    pub fn new(name: &str, variable: &GameConstantsConstantVariable<IdString>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameConstantsConstantBase::new(name),
            variable: variable.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GameConstantsConstant for GameConstantsIdConstant {
    fn game_constants_constant_base(&self) -> &GameConstantsConstantBase {
        &self.base
    }
    fn game_constants_constant_rc(&self) -> Rc<dyn GameConstantsConstant> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let value = IdString::new_name(Some(&ini.value()));
        (self.variable)(&mut |variable| *variable = value);
    }
    fn census(&self, census: &Rc<CensusWriter>) {
        let mut value = IdString::default();
        (self.variable)(&mut |variable| value = *variable);
        census.hex(Some(&self.base.name), value.get_id());
    }
}
