use crate::common::BehaviorEvent;
use crate::common::BehaviorEventBase;
use crate::common::ObjectId;
use crate::common::ObjectType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FormationEvent {
    pub this: Weak<Self>,
    pub base: BehaviorEventBase,
    pub dock_host_type: Cell<ObjectType>,
    pub leader: Cell<ObjectId>,
    pub docking: Cell<bool>,
}

impl FormationEvent {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorEventBase::new(),
            dock_host_type: Cell::new(Default::default()),
            leader: Cell::new(Default::default()),
            docking: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl BehaviorEvent for FormationEvent {
    fn behavior_event_base(&self) -> &BehaviorEventBase {
        &self.base
    }
    fn behavior_event_rc(&self) -> Rc<dyn BehaviorEvent> {
        self.rc()
    }
}
