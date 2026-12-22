use crate::common::ObjectId;
use crate::content::GuideWaypointKind;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GuideWaypoint {
    pub this: Weak<Self>,
    pub kind: Cell<GuideWaypointKind>,
    pub start: Cell<Vector>,
    pub end: Cell<Vector>,
    pub start_ring: Cell<ObjectId>,
    pub end_ring: Cell<ObjectId>,
}

impl GuideWaypoint {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            kind: Cell::new(GuideWaypointKind::StraightFlight),
            ..Default::default()
        })
    }
    pub fn new_start_end(start: Vector, end: Vector) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            kind: Cell::new(GuideWaypointKind::StraightFlight),
            start: Cell::new(start),
            end: Cell::new(end),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<GuideWaypoint> {
        let copy = GuideWaypoint::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<GuideWaypoint>) {
        self.kind.set(other.kind.get());
        self.start.set(other.start.get());
        self.end.set(other.end.get());
        self.start_ring.set(other.start_ring.get());
        self.end_ring.set(other.end_ring.get());
    }
}
