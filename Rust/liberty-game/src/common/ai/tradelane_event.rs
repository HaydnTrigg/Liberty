use crate::common::BehaviorEvent;
use crate::common::BehaviorEventBase;
use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradelaneEvent {
    pub this: Weak<Self>,
    pub base: BehaviorEventBase,
    pub enter: Cell<bool>,
    pub exit_lane: Cell<bool>,
    pub instant: Cell<bool>,
    pub ship: Cell<ObjectId>,
    pub entry_ring: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
}

impl TradelaneEvent {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorEventBase::new(),
            enter: Cell::new(Default::default()),
            exit_lane: Cell::new(Default::default()),
            instant: Cell::new(Default::default()),
            ship: Cell::new(Default::default()),
            entry_ring: Cell::new(Default::default()),
            next_ring: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl BehaviorEvent for TradelaneEvent {
    fn behavior_event_base(&self) -> &BehaviorEventBase {
        &self.base
    }
    fn behavior_event_rc(&self) -> Rc<dyn BehaviorEvent> {
        self.rc()
    }
}
