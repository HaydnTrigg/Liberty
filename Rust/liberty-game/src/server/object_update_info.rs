use crate::common::ObjectId;
use crate::common::RemoteMotion;
use crate::common::ai::BehaviorType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ObjectUpdateInfo {
    pub this: Weak<Self>,
    pub object_id: Cell<ObjectId>,
    pub motion: Cell<RemoteMotion>,
    pub throttle: Cell<f32>,
    pub state: Cell<BehaviorType>,
    pub time: Cell<f64>,
}

impl ObjectUpdateInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object_id: Cell::new(Default::default()),
            motion: Cell::new(Default::default()),
            throttle: Cell::new(Default::default()),
            state: Cell::new(Default::default()),
            time: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
