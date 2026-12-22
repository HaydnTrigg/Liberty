use crate::common::ObjectId;

#[derive(Clone, Copy, Default)]
pub struct UseItemRequest {
    pub ship: ObjectId,
    pub id: u16,
    pub count: u16,
}
