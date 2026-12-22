use crate::common::BehaviorEvent;
use crate::common::BehaviorEventBase;
use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissileEvent {
    pub this: Weak<Self>,
    pub base: BehaviorEventBase,
    pub missile: Cell<ObjectId>,
}

impl MissileEvent {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorEventBase::new(),
            missile: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl BehaviorEvent for MissileEvent {
    fn behavior_event_base(&self) -> &BehaviorEventBase {
        &self.base
    }
    fn behavior_event_rc(&self) -> Rc<dyn BehaviorEvent> {
        self.rc()
    }
}
