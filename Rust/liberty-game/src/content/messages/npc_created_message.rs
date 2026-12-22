use crate::content::NpcShip;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcCreatedMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub ship: Rc<NpcShip>,
}

impl NpcCreatedMessage {
    pub fn new() -> Rc<Self> {
        panic!("NpcCreatedMessage requires its Ship member.")
    }
    pub fn new_ship(ship: Rc<NpcShip>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            ship,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for NpcCreatedMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
