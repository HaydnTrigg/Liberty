use crate::common::ObjectId;
use crate::common::ai::BehaviorType;
use glam::{Quat, Vec3};

#[derive(Clone, Copy, Default)]
pub struct UpdateObjectData {
    pub state: BehaviorType,
    pub object_id: ObjectId,
    pub position: Vec3,
    pub orientation: Quat,
    pub timestamp: f32,
    pub throttle: f32,
}

impl UpdateObjectData {
    pub fn new() -> Self {
        Self {
            state: BehaviorType::Null,
            object_id: ObjectId::none(),
            position: Vec3::ZERO,
            orientation: Quat::IDENTITY,
            timestamp: 0.0,
            throttle: 0.0,
        }
    }
}
