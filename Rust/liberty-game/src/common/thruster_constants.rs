use crate::common::IdString;
use std::cell::Cell;

thread_local! {
    static THRUSTER_CONSTANTS_EXTERIOR_SOUND_NAME: Cell<IdString> = Cell::new(IdString::new_name(Some("exterior_thruster_sound")));
    static THRUSTER_CONSTANTS_INSIDE_CONE_ANGLE: Cell<f32> = const { Cell::new(60.0) };
    static THRUSTER_CONSTANTS_INTERIOR_SOUND_NAME: Cell<IdString> = Cell::new(IdString::new_name(Some("interior_thruster_sound")));
    static THRUSTER_CONSTANTS_MAX_VOLUME_FORCE: Cell<f32> = const { Cell::new(20000.0) };
    static THRUSTER_CONSTANTS_MIN_VOLUME_FORCE: Cell<f32> = const { Cell::new(5000.0) };
    static THRUSTER_CONSTANTS_OUTSIDE_CONE_ANGLE: Cell<f32> = const { Cell::new(220.0) };
    static THRUSTER_CONSTANTS_OUTSIDE_CONE_ATTENUATION: Cell<f32> = const { Cell::new(-10.0) };
}

pub struct ThrusterConstants;

impl ThrusterConstants {
    pub fn exterior_sound_name() -> IdString {
        THRUSTER_CONSTANTS_EXTERIOR_SOUND_NAME.with(Cell::get)
    }
    pub fn set_exterior_sound_name(value: IdString) {
        THRUSTER_CONSTANTS_EXTERIOR_SOUND_NAME.with(|cell| cell.set(value));
    }
    pub fn inside_cone_angle() -> f32 {
        THRUSTER_CONSTANTS_INSIDE_CONE_ANGLE.with(Cell::get)
    }
    pub fn set_inside_cone_angle(value: f32) {
        THRUSTER_CONSTANTS_INSIDE_CONE_ANGLE.with(|cell| cell.set(value));
    }
    pub fn interior_sound_name() -> IdString {
        THRUSTER_CONSTANTS_INTERIOR_SOUND_NAME.with(Cell::get)
    }
    pub fn set_interior_sound_name(value: IdString) {
        THRUSTER_CONSTANTS_INTERIOR_SOUND_NAME.with(|cell| cell.set(value));
    }
    pub fn max_volume_force() -> f32 {
        THRUSTER_CONSTANTS_MAX_VOLUME_FORCE.with(Cell::get)
    }
    pub fn set_max_volume_force(value: f32) {
        THRUSTER_CONSTANTS_MAX_VOLUME_FORCE.with(|cell| cell.set(value));
    }
    pub fn min_volume_force() -> f32 {
        THRUSTER_CONSTANTS_MIN_VOLUME_FORCE.with(Cell::get)
    }
    pub fn set_min_volume_force(value: f32) {
        THRUSTER_CONSTANTS_MIN_VOLUME_FORCE.with(|cell| cell.set(value));
    }
    pub fn outside_cone_angle() -> f32 {
        THRUSTER_CONSTANTS_OUTSIDE_CONE_ANGLE.with(Cell::get)
    }
    pub fn set_outside_cone_angle(value: f32) {
        THRUSTER_CONSTANTS_OUTSIDE_CONE_ANGLE.with(|cell| cell.set(value));
    }
    pub fn outside_cone_attenuation() -> f32 {
        THRUSTER_CONSTANTS_OUTSIDE_CONE_ATTENUATION.with(Cell::get)
    }
    pub fn set_outside_cone_attenuation(value: f32) {
        THRUSTER_CONSTANTS_OUTSIDE_CONE_ATTENUATION.with(|cell| cell.set(value));
    }
}
