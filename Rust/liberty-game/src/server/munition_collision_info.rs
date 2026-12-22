use crate::common::ArchetypeId;
use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MunitionCollisionInfo {
    pub this: Weak<Self>,
    pub munition: Cell<ArchetypeId>,
    pub attacker: Cell<ObjectId>,
    pub target: Cell<ObjectId>,
    pub target_sub_object: Cell<u16>,
}

impl MunitionCollisionInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            munition: Cell::new(Default::default()),
            attacker: Cell::new(Default::default()),
            target: Cell::new(Default::default()),
            target_sub_object: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
