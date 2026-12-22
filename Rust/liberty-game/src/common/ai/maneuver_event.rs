use crate::common::BehaviorEvent;
use crate::common::BehaviorEventBase;
use crate::common::ai::BehaviorType;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ManeuverEvent {
    pub this: Weak<Self>,
    pub base: BehaviorEventBase,
    pub maneuver: BehaviorType,
}

impl ManeuverEvent {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorEventBase::new(),
            maneuver: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl BehaviorEvent for ManeuverEvent {
    fn behavior_event_base(&self) -> &BehaviorEventBase {
        &self.base
    }
    fn behavior_event_rc(&self) -> Rc<dyn BehaviorEvent> {
        self.rc()
    }
}
