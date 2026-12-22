use crate::common::ClientId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::DialogButton;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PopUpDialogMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub client: Cell<ClientId>,
    pub button: Cell<DialogButton>,
}

impl PopUpDialogMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            client: Cell::new(Default::default()),
            button: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for PopUpDialogMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
