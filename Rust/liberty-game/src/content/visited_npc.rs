use crate::common::BaseId;
use crate::content::VisitedMissionState;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VisitedNpc {
    pub this: Weak<Self>,
    pub base_2: BaseId,
    pub npc: u32,
    pub meeting_count: Cell<i32>,
    pub mission_state: Cell<VisitedMissionState>,
}

impl VisitedNpc {
    pub fn new(base: BaseId, npc: u32, count: i32, state: VisitedMissionState) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_2: base,
            npc,
            meeting_count: Cell::new(count),
            mission_state: Cell::new(state),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
