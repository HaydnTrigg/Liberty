use crate::common::ObjectId;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct TradeLaneException {
    pub first_ring: ObjectId,
    pub last_ring: ObjectId,
}

impl TradeLaneException {
    pub fn new(first_ring: ObjectId, last_ring: ObjectId) -> Self {
        Self {
            first_ring,
            last_ring,
        }
    }
    pub fn first_ring(&self) -> ObjectId {
        self.first_ring
    }
    pub fn set_first_ring(&mut self, value: ObjectId) {
        self.first_ring = value;
    }
    pub fn last_ring(&self) -> ObjectId {
        self.last_ring
    }
    pub fn set_last_ring(&mut self, value: ObjectId) {
        self.last_ring = value;
    }
}
