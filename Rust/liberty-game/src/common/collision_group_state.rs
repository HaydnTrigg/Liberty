use std::hash::Hash;
use std::hash::Hasher;

#[derive(Clone, Copy, Default)]
pub struct CollisionGroupState {
    pub id: u16,
    pub health: f32,
}

impl PartialEq for CollisionGroupState {
    fn eq(&self, other: &Self) -> bool {
        self.id == other.id
    }
}

impl Eq for CollisionGroupState {}

impl Hash for CollisionGroupState {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (self.id as i32).hash(state);
    }
}
