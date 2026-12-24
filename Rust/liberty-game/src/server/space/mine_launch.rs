use crate::common::ArchetypeMine;
use crate::common::ObjectId;
use crate::common::SubObjectIds;
use glam::{Mat3, Vec3};
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MineLaunch {
    pub this: Weak<Self>,
    pub owner_id: Cell<ObjectId>,
    pub launcher_id: Cell<u16>,
    pub mine: Rc<ArchetypeMine>,
    pub position: Cell<Vec3>,
    pub orientation: Cell<Mat3>,
    pub velocity: Cell<Vec3>,
}

impl MineLaunch {
    pub fn new() -> Rc<Self> {
        panic!("A mine launch needs its mine.")
    }
    pub fn new_mine(mine: Rc<ArchetypeMine>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner_id: Cell::new(Default::default()),
            launcher_id: Cell::new(SubObjectIds::NONE),
            mine,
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
