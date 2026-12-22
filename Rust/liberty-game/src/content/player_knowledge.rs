use crate::common::StringId;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct PlayerKnowledge {
    pub id: StringId,
    pub count: u32,
}

impl PlayerKnowledge {
    pub fn new(id: StringId, count: u32) -> Self {
        Self { id, count }
    }
    pub fn id(&self) -> StringId {
        self.id
    }
    pub fn set_id(&mut self, value: StringId) {
        self.id = value;
    }
    pub fn count(&self) -> u32 {
        self.count
    }
    pub fn set_count(&mut self, value: u32) {
        self.count = value;
    }
}
