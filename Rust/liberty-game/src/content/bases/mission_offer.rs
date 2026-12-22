use crate::content::IReferenceCounted;
use crate::content::MissionCreateInfo;
use crate::content::MissionCreateInfoBase;
use crate::content::bases::IOfferContent;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionOffer {
    pub this: Weak<Self>,
    pub base: MissionCreateInfoBase,
    pub reference_count: Cell<i32>,
}

impl MissionOffer {
    pub fn new(info: &Rc<dyn MissionCreateInfo>) -> Rc<Self> {
        let offer = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionCreateInfoBase::new(),
            reference_count: Cell::new(1),
        });
        offer.copy_from(info);
        offer
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.return_to_creator();
    }
}

impl MissionCreateInfo for MissionOffer {
    fn mission_create_info_base(&self) -> &MissionCreateInfoBase {
        &self.base
    }
    fn mission_create_info_rc(&self) -> Rc<dyn MissionCreateInfo> {
        self.rc()
    }
}

impl IReferenceCounted for MissionOffer {
    fn reference_count(&self) -> i32 {
        self.reference_count.get()
    }
    fn set_reference_count(&self, value: i32) {
        self.reference_count.set(value);
    }
    fn delete(&self) {
        self.destruct();
    }
}

impl IOfferContent for MissionOffer {}
