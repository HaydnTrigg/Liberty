use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LoadGameMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub ini: RefCell<IniReader>,
}

impl LoadGameMessage {
    pub fn new(ini: IniReader) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            ini: RefCell::new(ini),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for LoadGameMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
