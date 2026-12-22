use crate::common::ObjectId;
use crate::common::ai::BehaviorType;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SimpleObjectUpdateInfo {
    pub this: Weak<Self>,
    pub object_id: Cell<ObjectId>,
    pub direction: Cell<Quaternion>,
    pub position: Cell<Vector>,
    pub timestamp: Cell<f32>,
    pub throttle: Cell<f32>,
    pub state: Cell<BehaviorType>,
}

impl SimpleObjectUpdateInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object_id: Cell::new(Default::default()),
            direction: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            timestamp: Cell::new(Default::default()),
            throttle: Cell::new(Default::default()),
            state: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
