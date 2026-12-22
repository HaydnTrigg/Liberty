use crate::server::EquippedObjectCreateInfo;
use crate::server::EquippedObjectCreateInfoBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SolarCreateInfo {
    pub this: Weak<Self>,
    pub base: EquippedObjectCreateInfoBase,
    pub dynamic: Cell<bool>,
    pub observer_reputation: Cell<i32>,
}

impl SolarCreateInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EquippedObjectCreateInfoBase::new(),
            dynamic: Cell::new(false),
            observer_reputation: Cell::new(-1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EquippedObjectCreateInfo for SolarCreateInfo {
    fn equipped_object_create_info_base(&self) -> &EquippedObjectCreateInfoBase {
        &self.base
    }
    fn equipped_object_create_info_rc(&self) -> Rc<dyn EquippedObjectCreateInfo> {
        self.rc()
    }
}
