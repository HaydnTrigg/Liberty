use std::cell::Cell;

thread_local! {
    static ENGINE_CONSTANTS_CRUISE_ACCELERATION_TIME: Cell<f32> = const { Cell::new(5.0) };
    static ENGINE_CONSTANTS_CRUISE_ATTENUATION_RANGE: Cell<f32> = const { Cell::new(0.0) };
    static ENGINE_CONSTANTS_CRUISE_DISRUPT_TIME: Cell<f32> = const { Cell::new(0.0) };
    static ENGINE_CONSTANTS_CRUISE_DRAG: Cell<f32> = const { Cell::new(3.0) };
    static ENGINE_CONSTANTS_CRUISE_STEADY_TIME: Cell<f32> = const { Cell::new(0.0) };
    static ENGINE_CONSTANTS_CRUISING_SPEED: Cell<f32> = const { Cell::new(300.0) };
    static ENGINE_CONSTANTS_DELTA_CRUISE_ATTENUATION_STEADY: Cell<f32> = const { Cell::new(0.0) };
    static ENGINE_CONSTANTS_DELTA_THROTTLE_ATTENUATION_CHANGING: Cell<f32> = const { Cell::new(0.0) };
    static ENGINE_CONSTANTS_DELTA_THROTTLE_ATTENUATION_STEADY: Cell<f32> = const { Cell::new(0.0) };
    static ENGINE_CONSTANTS_MAX_DELTA_FX_THROTTLE: Cell<f32> = const { Cell::new(0.1) };
    static ENGINE_CONSTANTS_MAX_ENGINE_FX_THROTTLE: Cell<f32> = const { Cell::new(0.9) };
    static ENGINE_CONSTANTS_THROTTLE_ATTENUATION_RANGE: Cell<f32> = const { Cell::new(0.0) };
    static ENGINE_CONSTANTS_THROTTLE_STEADY_TIME: Cell<f32> = const { Cell::new(0.0) };
}

pub struct EngineConstants;

impl EngineConstants {
    pub fn cruise_acceleration_time() -> f32 {
        ENGINE_CONSTANTS_CRUISE_ACCELERATION_TIME.with(Cell::get)
    }
    pub fn set_cruise_acceleration_time(value: f32) {
        ENGINE_CONSTANTS_CRUISE_ACCELERATION_TIME.with(|cell| cell.set(value));
    }
    pub fn cruise_attenuation_range() -> f32 {
        ENGINE_CONSTANTS_CRUISE_ATTENUATION_RANGE.with(Cell::get)
    }
    pub fn set_cruise_attenuation_range(value: f32) {
        ENGINE_CONSTANTS_CRUISE_ATTENUATION_RANGE.with(|cell| cell.set(value));
    }
    pub fn cruise_disrupt_time() -> f32 {
        ENGINE_CONSTANTS_CRUISE_DISRUPT_TIME.with(Cell::get)
    }
    pub fn set_cruise_disrupt_time(value: f32) {
        ENGINE_CONSTANTS_CRUISE_DISRUPT_TIME.with(|cell| cell.set(value));
    }
    pub fn cruise_drag() -> f32 {
        ENGINE_CONSTANTS_CRUISE_DRAG.with(Cell::get)
    }
    pub fn set_cruise_drag(value: f32) {
        ENGINE_CONSTANTS_CRUISE_DRAG.with(|cell| cell.set(value));
    }
    pub fn cruise_steady_time() -> f32 {
        ENGINE_CONSTANTS_CRUISE_STEADY_TIME.with(Cell::get)
    }
    pub fn set_cruise_steady_time(value: f32) {
        ENGINE_CONSTANTS_CRUISE_STEADY_TIME.with(|cell| cell.set(value));
    }
    pub fn cruising_speed() -> f32 {
        ENGINE_CONSTANTS_CRUISING_SPEED.with(Cell::get)
    }
    pub fn set_cruising_speed(value: f32) {
        ENGINE_CONSTANTS_CRUISING_SPEED.with(|cell| cell.set(value));
    }
    pub fn delta_cruise_attenuation_steady() -> f32 {
        ENGINE_CONSTANTS_DELTA_CRUISE_ATTENUATION_STEADY.with(Cell::get)
    }
    pub fn set_delta_cruise_attenuation_steady(value: f32) {
        ENGINE_CONSTANTS_DELTA_CRUISE_ATTENUATION_STEADY.with(|cell| cell.set(value));
    }
    pub fn delta_throttle_attenuation_changing() -> f32 {
        ENGINE_CONSTANTS_DELTA_THROTTLE_ATTENUATION_CHANGING.with(Cell::get)
    }
    pub fn set_delta_throttle_attenuation_changing(value: f32) {
        ENGINE_CONSTANTS_DELTA_THROTTLE_ATTENUATION_CHANGING.with(|cell| cell.set(value));
    }
    pub fn delta_throttle_attenuation_steady() -> f32 {
        ENGINE_CONSTANTS_DELTA_THROTTLE_ATTENUATION_STEADY.with(Cell::get)
    }
    pub fn set_delta_throttle_attenuation_steady(value: f32) {
        ENGINE_CONSTANTS_DELTA_THROTTLE_ATTENUATION_STEADY.with(|cell| cell.set(value));
    }
    pub fn max_delta_fx_throttle() -> f32 {
        ENGINE_CONSTANTS_MAX_DELTA_FX_THROTTLE.with(Cell::get)
    }
    pub fn set_max_delta_fx_throttle(value: f32) {
        ENGINE_CONSTANTS_MAX_DELTA_FX_THROTTLE.with(|cell| cell.set(value));
    }
    pub fn max_engine_fx_throttle() -> f32 {
        ENGINE_CONSTANTS_MAX_ENGINE_FX_THROTTLE.with(Cell::get)
    }
    pub fn set_max_engine_fx_throttle(value: f32) {
        ENGINE_CONSTANTS_MAX_ENGINE_FX_THROTTLE.with(|cell| cell.set(value));
    }
    pub fn throttle_attenuation_range() -> f32 {
        ENGINE_CONSTANTS_THROTTLE_ATTENUATION_RANGE.with(Cell::get)
    }
    pub fn set_throttle_attenuation_range(value: f32) {
        ENGINE_CONSTANTS_THROTTLE_ATTENUATION_RANGE.with(|cell| cell.set(value));
    }
    pub fn throttle_steady_time() -> f32 {
        ENGINE_CONSTANTS_THROTTLE_STEADY_TIME.with(Cell::get)
    }
    pub fn set_throttle_steady_time(value: f32) {
        ENGINE_CONSTANTS_THROTTLE_STEADY_TIME.with(|cell| cell.set(value));
    }
}
