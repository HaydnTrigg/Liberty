use crate::common::ArchetypeMunition;
use crate::common::ObjectId;
use crate::common::SubObjectIds;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MunitionImpact {
    pub this: Weak<Self>,
    pub attacker_id: Cell<ObjectId>,
    pub munition: Rc<ArchetypeMunition>,
    pub sub_object: Cell<u16>,
}

impl MunitionImpact {
    pub fn new() -> Rc<Self> {
        panic!("A munition impact needs its munition.")
    }
    pub fn new_munition(munition: Rc<ArchetypeMunition>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            attacker_id: Cell::new(Default::default()),
            munition,
            sub_object: Cell::new(SubObjectIds::NONE),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
