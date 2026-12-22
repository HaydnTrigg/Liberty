use crate::common::ClientId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterLoadedMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub client: ClientId,
    pub ini: RefCell<IniReader>,
}

impl CharacterLoadedMessage {
    pub fn new(client: ClientId, ini: IniReader) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            client,
            ini: RefCell::new(ini),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for CharacterLoadedMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
