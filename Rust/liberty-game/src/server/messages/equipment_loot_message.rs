use crate::common::EquipmentItem;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EquipmentLootMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub system: Cell<SystemId>,
    pub inflictor: Cell<ObjectId>,
    pub object: Cell<ObjectId>,
    pub item: Rc<EquipmentItem>,
}

impl EquipmentLootMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            system: Cell::new(Default::default()),
            inflictor: Cell::new(Default::default()),
            object: Cell::new(Default::default()),
            item: EquipmentItem::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for EquipmentLootMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
