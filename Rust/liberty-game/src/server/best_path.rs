use crate::server::BestPathWaypoint;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BestPath {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub failed: Cell<bool>,
    pub jump_holes: Cell<bool>,
    pub waypoints: RefCell<Vec<BestPathWaypoint>>,
}

impl BestPath {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(0),
            failed: Cell::new(false),
            jump_holes: Cell::new(false),
            waypoints: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<BestPath>) {
        self.id.set(other.id.get());
        self.failed.set(other.failed.get());
        self.jump_holes.set(other.jump_holes.get());
        self.waypoints.borrow_mut().clear();
        let waypoints = other.waypoints.borrow().clone();
        self.waypoints.borrow_mut().extend(waypoints);
    }
}
