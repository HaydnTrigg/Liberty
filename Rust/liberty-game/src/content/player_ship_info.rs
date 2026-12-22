use crate::common::ObjectId;
use crate::content::NpcDirectivesInfo;
use crate::content::NpcDirectivesInfoBase;
use crate::content::NpcObjectInfo;
use crate::content::NpcObjectInfoBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PlayerShipInfo {
    pub this: Weak<Self>,
    pub base: NpcDirectivesInfoBase,
    pub ship: Cell<ObjectId>,
}

impl PlayerShipInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectivesInfoBase::new(),
            ship: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl NpcObjectInfo for PlayerShipInfo {
    fn npc_object_info_base(&self) -> &NpcObjectInfoBase {
        &self.base.base
    }
    fn npc_object_info_rc(&self) -> Rc<dyn NpcObjectInfo> {
        self.rc()
    }
    fn destruct(&self) {
        crate::content::npc_directives_info_destruct(self)
    }
}

impl NpcDirectivesInfo for PlayerShipInfo {
    fn npc_directives_info_base(&self) -> &NpcDirectivesInfoBase {
        &self.base
    }
    fn npc_directives_info_rc(&self) -> Rc<dyn NpcDirectivesInfo> {
        self.rc()
    }
}
