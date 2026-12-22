use crate::common::GoodId;
use crate::common::ObjectId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LootCreatedMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub id: Cell<ObjectId>,
    pub owner: Cell<ObjectId>,
    pub good: Cell<GoodId>,
    pub units: Cell<u32>,
}

impl LootCreatedMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            id: Cell::new(Default::default()),
            owner: Cell::new(Default::default()),
            good: Cell::new(Default::default()),
            units: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for LootCreatedMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
