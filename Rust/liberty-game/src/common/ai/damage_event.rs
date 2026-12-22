use crate::common::BehaviorEvent;
use crate::common::BehaviorEventBase;
use crate::common::DamageCause;
use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DamageEvent {
    pub this: Weak<Self>,
    pub base: BehaviorEventBase,
    pub ship: Cell<ObjectId>,
    pub cause: Cell<DamageCause>,
    pub amount: Cell<f32>,
}

impl DamageEvent {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorEventBase::new(),
            ship: Cell::new(Default::default()),
            cause: Cell::new(Default::default()),
            amount: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl BehaviorEvent for DamageEvent {
    fn behavior_event_base(&self) -> &BehaviorEventBase {
        &self.base
    }
    fn behavior_event_rc(&self) -> Rc<dyn BehaviorEvent> {
        self.rc()
    }
}
