use crate::common::BehaviorEvent;
use crate::common::BehaviorEventBase;
use crate::common::ObjectId;
use crate::common::ObjectType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ObjectGoneEvent {
    pub this: Weak<Self>,
    pub base: BehaviorEventBase,
    pub gate: Cell<ObjectId>,
    pub gate_type: Cell<ObjectType>,
    pub ship: Cell<ObjectId>,
}

impl ObjectGoneEvent {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorEventBase::new(),
            gate: Cell::new(Default::default()),
            gate_type: Cell::new(Default::default()),
            ship: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl BehaviorEvent for ObjectGoneEvent {
    fn behavior_event_base(&self) -> &BehaviorEventBase {
        &self.base
    }
    fn behavior_event_rc(&self) -> Rc<dyn BehaviorEvent> {
        self.rc()
    }
}
