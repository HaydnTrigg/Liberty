use crate::content::encounters::EncounterShipGroup;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterShipGroups {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<Rc<EncounterShipGroup>>>,
}

impl EncounterShipGroups {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn has_waiting(&self) -> bool {
        for group in self.base.borrow().iter() {
            if group.required.get() && !group.spawned.get() {
                return true;
            }
        }
        false
    }
}
