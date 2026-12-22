use std::cell::Cell;

thread_local! {
    static COMM_CONSTANTS_CHATTER_MAX_DISTANCE: Cell<f32> = const { Cell::new(2000.0) };
    static COMM_CONSTANTS_CHATTER_MAX_DISTANCE_ATTENUATION: Cell<f32> = const { Cell::new(-20.0) };
    static COMM_CONSTANTS_CHATTER_START_ATTENUATION: Cell<f32> = const { Cell::new(-5.0) };
    static COMM_CONSTANTS_CONFLICT_PRIORITY_CUTOFF: Cell<i32> = const { Cell::new(-2) };
    static COMM_CONSTANTS_PLAYER_FAR_DISTANCE: Cell<f32> = const { Cell::new(2000.0) };
    static COMM_CONSTANTS_PLAYER_FAR_DISTANCE_ATTENUATION: Cell<f32> = const { Cell::new(-15.0) };
    static COMM_CONSTANTS_WALLA_MAX_DISTANCE: Cell<f32> = const { Cell::new(2500.0) };
    static COMM_CONSTANTS_WALLA_MAX_DISTANCE_ATTENUATION: Cell<f32> = const { Cell::new(-26.0) };
    static COMM_CONSTANTS_WALLA_PRIORITY_CUTOFF: Cell<i32> = const { Cell::new(-4) };
    static COMM_CONSTANTS_WALLA_START_ATTENUATION: Cell<f32> = const { Cell::new(-8.0) };
}

pub struct CommConstants;

impl CommConstants {
    pub fn chatter_max_distance() -> f32 {
        COMM_CONSTANTS_CHATTER_MAX_DISTANCE.with(Cell::get)
    }
    pub fn set_chatter_max_distance(value: f32) {
        COMM_CONSTANTS_CHATTER_MAX_DISTANCE.with(|cell| cell.set(value));
    }
    pub fn chatter_max_distance_attenuation() -> f32 {
        COMM_CONSTANTS_CHATTER_MAX_DISTANCE_ATTENUATION.with(Cell::get)
    }
    pub fn set_chatter_max_distance_attenuation(value: f32) {
        COMM_CONSTANTS_CHATTER_MAX_DISTANCE_ATTENUATION.with(|cell| cell.set(value));
    }
    pub fn chatter_start_attenuation() -> f32 {
        COMM_CONSTANTS_CHATTER_START_ATTENUATION.with(Cell::get)
    }
    pub fn set_chatter_start_attenuation(value: f32) {
        COMM_CONSTANTS_CHATTER_START_ATTENUATION.with(|cell| cell.set(value));
    }
    pub fn conflict_priority_cutoff() -> i32 {
        COMM_CONSTANTS_CONFLICT_PRIORITY_CUTOFF.with(Cell::get)
    }
    pub fn set_conflict_priority_cutoff(value: i32) {
        COMM_CONSTANTS_CONFLICT_PRIORITY_CUTOFF.with(|cell| cell.set(value));
    }
    pub fn player_far_distance() -> f32 {
        COMM_CONSTANTS_PLAYER_FAR_DISTANCE.with(Cell::get)
    }
    pub fn set_player_far_distance(value: f32) {
        COMM_CONSTANTS_PLAYER_FAR_DISTANCE.with(|cell| cell.set(value));
    }
    pub fn player_far_distance_attenuation() -> f32 {
        COMM_CONSTANTS_PLAYER_FAR_DISTANCE_ATTENUATION.with(Cell::get)
    }
    pub fn set_player_far_distance_attenuation(value: f32) {
        COMM_CONSTANTS_PLAYER_FAR_DISTANCE_ATTENUATION.with(|cell| cell.set(value));
    }
    pub fn walla_max_distance() -> f32 {
        COMM_CONSTANTS_WALLA_MAX_DISTANCE.with(Cell::get)
    }
    pub fn set_walla_max_distance(value: f32) {
        COMM_CONSTANTS_WALLA_MAX_DISTANCE.with(|cell| cell.set(value));
    }
    pub fn walla_max_distance_attenuation() -> f32 {
        COMM_CONSTANTS_WALLA_MAX_DISTANCE_ATTENUATION.with(Cell::get)
    }
    pub fn set_walla_max_distance_attenuation(value: f32) {
        COMM_CONSTANTS_WALLA_MAX_DISTANCE_ATTENUATION.with(|cell| cell.set(value));
    }
    pub fn walla_priority_cutoff() -> i32 {
        COMM_CONSTANTS_WALLA_PRIORITY_CUTOFF.with(Cell::get)
    }
    pub fn set_walla_priority_cutoff(value: i32) {
        COMM_CONSTANTS_WALLA_PRIORITY_CUTOFF.with(|cell| cell.set(value));
    }
    pub fn walla_start_attenuation() -> f32 {
        COMM_CONSTANTS_WALLA_START_ATTENUATION.with(Cell::get)
    }
    pub fn set_walla_start_attenuation(value: f32) {
        COMM_CONSTANTS_WALLA_START_ATTENUATION.with(|cell| cell.set(value));
    }
}
