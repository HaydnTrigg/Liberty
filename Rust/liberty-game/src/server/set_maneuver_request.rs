use crate::common::ObjectId;
use crate::common::ai::BehaviorType;

#[derive(Clone, Copy, Default)]
pub struct SetManeuverRequest {
    pub target: ObjectId,
    pub ship: ObjectId,
    pub maneuver: BehaviorType,
}
