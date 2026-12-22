use crate::common::ObjectId;

#[derive(Clone, Copy, Default)]
pub struct DamageHit {
    pub attacker_id: ObjectId,
    pub sub_object: u16,
    pub damage: f32,
}
