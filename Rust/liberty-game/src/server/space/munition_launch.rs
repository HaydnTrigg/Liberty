use crate::common::ArchetypeMunition;
use crate::common::ObjectId;
use crate::common::SubObjectIds;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MunitionLaunch {
    pub this: Weak<Self>,
    pub owner_id: Cell<ObjectId>,
    pub launcher_id: Cell<u16>,
    pub munition: Rc<ArchetypeMunition>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub velocity: Cell<Vector>,
    pub target_id: Cell<ObjectId>,
    pub target_sub_object: Cell<u16>,
}

impl MunitionLaunch {
    pub fn new() -> Rc<Self> {
        panic!("A munition launch needs its munition.")
    }
    pub fn new_munition(munition: Rc<ArchetypeMunition>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner_id: Cell::new(Default::default()),
            launcher_id: Cell::new(SubObjectIds::NONE),
            munition,
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
            velocity: Cell::new(Default::default()),
            target_id: Cell::new(Default::default()),
            target_sub_object: Cell::new(SubObjectIds::NONE),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
