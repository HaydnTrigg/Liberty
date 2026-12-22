use crate::common::ClientId;
use crate::common::ObjectId;
use crate::common::ai::BehaviorType;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ManeuverMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub client: Cell<ClientId>,
    pub ship: Cell<ObjectId>,
    pub maneuver: Cell<BehaviorType>,
}

impl ManeuverMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            client: Cell::new(Default::default()),
            ship: Cell::new(Default::default()),
            maneuver: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for ManeuverMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
