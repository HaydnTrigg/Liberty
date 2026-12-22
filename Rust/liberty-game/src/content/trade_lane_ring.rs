use crate::common::ObjectId;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradeLaneRing {
    pub this: Weak<Self>,
    pub ring: Cell<ObjectId>,
    pub position: Cell<Vector>,
    pub transform: Cell<Transform>,
}

impl TradeLaneRing {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring: Cell::new(ObjectId::default()),
            position: Cell::new(Vector::default()),
            transform: Cell::new(Transform::identity()),
        })
    }
    pub fn new_id_position_orientation(
        id: ObjectId,
        position: Vector,
        orientation: Transform,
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
