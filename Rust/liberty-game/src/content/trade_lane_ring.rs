use crate::common::ObjectId;
use glam::{Affine3, Vec3};
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradeLaneRing {
    pub this: Weak<Self>,
    pub ring: Cell<ObjectId>,
    pub position: Cell<Vec3>,
    pub transform: Cell<Affine3>,
}

impl TradeLaneRing {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring: Cell::new(ObjectId::default()),
            position: Cell::new(Vec3::default()),
            transform: Cell::new(Affine3::IDENTITY),
        })
    }
    pub fn new_id_position_orientation(
        id: ObjectId,
        position: Vec3,
        orientation: Affine3,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring: Cell::new(id),
            position: Cell::new(position),
            transform: Cell::new(orientation),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<TradeLaneRing> {
        TradeLaneRing::new_id_position_orientation(
            self.ring.get(),
            self.position.get(),
            self.transform.get(),
        )
    }
    pub fn copy_from(&self, other: &Rc<TradeLaneRing>) {
        self.ring.set(other.ring.get());
        self.position.set(other.position.get());
        self.transform.set(other.transform.get());
    }
}
