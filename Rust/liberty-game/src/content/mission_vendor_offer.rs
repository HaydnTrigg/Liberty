use crate::content::MissionCreateInfo;
use crate::content::MissionCreateInfoBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionVendorOffer {
    pub this: Weak<Self>,
    pub handle: Cell<u32>,
    pub id: Cell<u32>,
    pub info: Rc<dyn MissionCreateInfo>,
}

impl MissionVendorOffer {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handle: Cell::new(0),
            id: Cell::new(0),
            info: MissionCreateInfoBase::new_rc(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
