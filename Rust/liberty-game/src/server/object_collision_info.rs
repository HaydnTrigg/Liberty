use crate::common::ObjectId;

#[derive(Clone, Copy, Default)]
pub struct ObjectCollisionInfo {
    pub attacker: ObjectId,
    pub target: ObjectId,
    pub target_sub_object: u16,
    pub damage: f32,
}
