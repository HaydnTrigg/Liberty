use crate::common::GoodId;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct GoodCount {
    pub id: GoodId,
    pub count: u32,
}

impl GoodCount {
    pub fn new(id: GoodId, count: u32) -> Self {
        Self { id, count }
    }
    pub fn id(&self) -> GoodId {
        self.id
    }
    pub fn set_id(&mut self, value: GoodId) {
        self.id = value;
    }
    pub fn count(&self) -> u32 {
        self.count
    }
    pub fn set_count(&mut self, value: u32) {
        self.count = value;
    }
}
