use crate::common::GoodId;
use crate::common::ObjectId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TractoredMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub loot: Cell<ObjectId>,
    pub ship: Cell<ObjectId>,
    pub cargo_id: Cell<u16>,
    pub good: Cell<GoodId>,
    pub count: Cell<u32>,
}

impl TractoredMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            loot: Cell::new(Default::default()),
            ship: Cell::new(Default::default()),
            cargo_id: Cell::new(Default::default()),
            good: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for TractoredMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
