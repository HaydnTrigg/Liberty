use crate::common::ClientId;
use crate::common::EquipmentItemVector;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::DestroyType;
use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ObjectDestroyedMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub object: Cell<ObjectId>,
    pub killer: Cell<ObjectId>,
    pub system: Cell<SystemId>,
    pub owner_player: Cell<ClientId>,
    pub r#type: Cell<DestroyType>,
    pub position: Cell<Vec3>,
    pub loot: Rc<EquipmentItemVector>,
}

impl ObjectDestroyedMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            object: Cell::new(Default::default()),
            killer: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            owner_player: Cell::new(Default::default()),
            r#type: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            loot: EquipmentItemVector::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for ObjectDestroyedMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
