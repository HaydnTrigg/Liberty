use crate::common::ClientId;
use crate::common::OfferResponseType;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionResponseMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub id: Cell<u32>,
    pub r#type: Cell<OfferResponseType>,
    pub accepted: Cell<bool>,
    pub client: Cell<ClientId>,
}

impl MissionResponseMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            id: Cell::new(Default::default()),
            r#type: Cell::new(Default::default()),
            accepted: Cell::new(Default::default()),
            client: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for MissionResponseMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
