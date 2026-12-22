use crate::common::ObjectId;
use crate::common::ai::BehaviorType;
use crate::network::PacketQuaternion;
use crate::network::PacketVector;

#[derive(Clone, Copy, Default)]
pub struct UpdateObjectData {
    pub state: BehaviorType,
    pub object_id: ObjectId,
    pub position: PacketVector,
    pub orientation: PacketQuaternion,
    pub timestamp: f32,
    pub throttle: f32,
}

impl UpdateObjectData {
    pub fn new() -> Self {
        Self {
            state: BehaviorType::Null,
            object_id: ObjectId::none(),
            position: PacketVector::default(),
            orientation: PacketQuaternion::new(),
            timestamp: 0.0,
            throttle: 0.0,
        }
    }
}
