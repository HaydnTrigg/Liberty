use crate::common::ObjectId;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FireWeaponRequest {
    pub this: Weak<Self>,
    pub object: Cell<ObjectId>,
    pub target: Cell<Vector>,
    pub hardpoint_ids: RefCell<Vec<u16>>,
}

impl FireWeaponRequest {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Cell::new(ObjectId::default()),
            target: Cell::new(Vector::new(f32::MAX, f32::MAX, f32::MAX)),
            hardpoint_ids: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
