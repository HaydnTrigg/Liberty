use crate::common::SimpleObject;
use crate::common::SubObjectIds;
use glam::{Mat3, Vec3};
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ProjectileLaunchInfo {
    pub this: Weak<Self>,
    pub position: Cell<Vec3>,
    pub orientation: Cell<Mat3>,
    pub velocity: Cell<Vec3>,
    pub target: RefCell<Option<Rc<dyn SimpleObject>>>,
    pub target_sub_object_id: Cell<u16>,
}

impl ProjectileLaunchInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
            velocity: Cell::new(Default::default()),
            target: RefCell::new(None),
            target_sub_object_id: Cell::new(SubObjectIds::NONE),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
