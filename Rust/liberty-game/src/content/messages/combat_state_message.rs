use crate::common::ObjectId;
use crate::common::SystemId;
use crate::common::ai::CombatState;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CombatStateMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub r#type: Cell<CombatState>,
    pub sender: Cell<ObjectId>,
    pub receiver: Cell<ObjectId>,
    pub system: Cell<SystemId>,
}

impl CombatStateMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            r#type: Cell::new(Default::default()),
            sender: Cell::new(Default::default()),
            receiver: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for CombatStateMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
