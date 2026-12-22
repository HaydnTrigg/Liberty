use std::cell::Cell;

thread_local! {
    static CAMERA_DISTANCES_FAR_DISTANCE: Cell<f32> = const { Cell::new(21000.0) };
    static CAMERA_DISTANCES_FADE_DISTANCE: Cell<f32> = const { Cell::new(20000.0) };
}

pub struct CameraDistances;

impl CameraDistances {
    pub const FADE_RANGE: f32 = 1000.0;
    pub const DEFAULT_FADE_DISTANCE: f32 = 20000.0;
    pub const MAX_Z_FAR: f32 = 250000.0;
    pub fn static_far_distance() -> f32 {
        CAMERA_DISTANCES_FAR_DISTANCE.with(Cell::get)
    }
    pub fn set_static_far_distance(value: f32) {
        CAMERA_DISTANCES_FAR_DISTANCE.with(|cell| cell.set(value));
    }
    pub fn fade_distance() -> f32 {
        CAMERA_DISTANCES_FADE_DISTANCE.with(Cell::get)
    }
    pub fn set_fade_distance(value: f32) {
        CAMERA_DISTANCES_FADE_DISTANCE.with(|cell| cell.set(value));
    }
    pub const COCKPIT_Z_NEAR: f32 = 0.05;
    pub const COCKPIT_Z_FAR: f32 = 500.0;
    pub const INTERFACE_Z_NEAR: f32 = 0.1;
    pub const INTERFACE_Z_FAR: f32 = 1000.0;
    pub fn reset_far_distance() {
        CameraDistances::set_fade_distance(CameraDistances::DEFAULT_FADE_DISTANCE);
        CameraDistances::set_static_far_distance(
            CameraDistances::DEFAULT_FADE_DISTANCE + CameraDistances::FADE_RANGE,
        );
    }
    pub fn set_far_distance(distance: f32) {
        let mut distance = distance;
        if distance <= CameraDistances::FADE_RANGE {
            distance = CameraDistances::FADE_RANGE;
        }
        CameraDistances::set_static_far_distance(distance);
        CameraDistances::set_fade_distance(distance - CameraDistances::FADE_RANGE);
    }
}
