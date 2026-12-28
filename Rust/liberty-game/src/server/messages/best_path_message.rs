use crate::common::ClientId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BestPathMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub client: Cell<ClientId>,
    pub id: Cell<u32>,
    pub from_system: Cell<SystemId>,
    pub from: Cell<Vec3>,
    pub to: Cell<Vec3>,
    pub to_system: Cell<SystemId>,
    pub jump_holes: Cell<bool>,
}

impl BestPathMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            client: Cell::new(Default::default()),
            id: Cell::new(Default::default()),
            from_system: Cell::new(Default::default()),
            from: Cell::new(Default::default()),
            to: Cell::new(Default::default()),
            to_system: Cell::new(Default::default()),
            jump_holes: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for BestPathMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
