use crate::common::ObjectId;

#[derive(Clone, Copy, Default)]
pub struct BadlandsCollisionInfo {
    pub mine: ObjectId,
    pub object: ObjectId,
}
