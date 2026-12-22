use crate::utility::*;

#[derive(Clone, Copy, Default)]
pub struct OldSyncRotation {
    pub rotation_speed: FloatPoint,
    pub rotation_world_from_core_next_psi: FloatQuaternion,
    pub was_pushed_during_impact_system: bool,
}

impl OldSyncRotation {
    pub fn new() -> OldSyncRotation {
        OldSyncRotation::default()
    }
}
