use crate::common::ClientId;
use crate::content::NameLimits;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RumorHeardMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub client: Cell<ClientId>,
    pub fixture: RefCell<String>,
}

impl RumorHeardMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            client: Cell::new(Default::default()),
            fixture: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn fixture(&self) -> String {
        self.fixture.borrow().clone()
    }
    pub fn set_fixture(&self, value: String) {
        *self.fixture.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
}

impl ControllerMessage for RumorHeardMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
