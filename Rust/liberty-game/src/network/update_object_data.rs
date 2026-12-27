use crate::common::ObjectId;
use crate::common::RemoteMotion;
use crate::common::ai::BehaviorType;

#[derive(Clone, Copy, Default)]
pub struct UpdateObjectData {
    pub state: BehaviorType,
    pub object_id: ObjectId,
    pub motion: RemoteMotion,
    pub throttle: f32,
}

impl UpdateObjectData {
    pub fn new() -> Self {
        Self {
            state: BehaviorType::Null,
            object_id: ObjectId::none(),
            motion: RemoteMotion::default(),
            throttle: 0.0,
        }
    }
}
