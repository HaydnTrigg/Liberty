use crate::common::VisitState;

#[derive(Clone, Copy, Default)]
pub struct VisitEntry {
    pub id: u32,
    pub visit: VisitState,
}

impl VisitEntry {
    pub fn new() -> Self {
        Self {
            id: 0,
            visit: VisitState::None,
        }
    }
}
