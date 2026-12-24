use crate::common::ObjectId;
use glam::{Affine3, Vec3};
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradeLaneRingInfo {
    pub this: Weak<Self>,
    pub ring_id: Cell<ObjectId>,
    pub position: Cell<Vec3>,
    pub transform: Cell<Affine3>,
    pub previous_ring: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
}

impl TradeLaneRingInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring_id: Cell::new(ObjectId::default()),
            position: Cell::new(Vec3::default()),
            transform: Cell::new(Affine3::IDENTITY),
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
