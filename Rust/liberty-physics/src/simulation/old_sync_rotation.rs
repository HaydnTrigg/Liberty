use glam::{Quat, Vec3};

#[derive(Clone, Copy, Default)]
pub struct OldSyncRotation {
    pub rotation_speed: Vec3,
    pub rotation_world_from_core_next_psi: Quat,
    pub was_pushed_during_impact_system: bool,
}

impl OldSyncRotation {
    pub fn new() -> OldSyncRotation {
        OldSyncRotation::default()
    }
}
