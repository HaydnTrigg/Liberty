use crate::common::ArchetypeMunition;
use crate::common::ObjectId;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ProjectileLaunch {
    pub this: Weak<Self>,
    pub owner_id: Cell<ObjectId>,
    pub munition: Rc<ArchetypeMunition>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub velocity: Cell<Vector>,
}

impl ProjectileLaunch {
    pub fn new() -> Rc<Self> {
        panic!("A projectile launch needs its munition.")
    }
    pub fn new_munition(munition: Rc<ArchetypeMunition>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner_id: Cell::new(Default::default()),
            munition,
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
            velocity: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
