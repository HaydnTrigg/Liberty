use crate::common::ObjectId;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradeLaneRingInfo {
    pub this: Weak<Self>,
    pub ring_id: Cell<ObjectId>,
    pub position: Cell<Vector>,
    pub transform: Cell<Transform>,
    pub previous_ring: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
}

impl TradeLaneRingInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring_id: Cell::new(ObjectId::default()),
            position: Cell::new(Vector::default()),
            transform: Cell::new(Transform::identity()),
            previous_ring: Cell::new(ObjectId::default()),
            next_ring: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
