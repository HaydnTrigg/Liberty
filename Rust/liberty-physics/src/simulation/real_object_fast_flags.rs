use crate::simulation::*;

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct RealObjectFastFlags {
    pub object_movement_state: MovementType,
    pub collision_detection_enabled: bool,
    pub shift_core_from_object_is_zero: bool,
}
