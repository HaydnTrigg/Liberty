use crate::common::ObjectId;
use crate::content::ArrivalMethod;
use crate::content::PathDirection;
use crate::content::SystemPatrolPath;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MetaBehaviorRoute {
    pub this: Weak<Self>,
    pub r#type: Cell<ArrivalMethod>,
    pub ring: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
    pub home: Cell<ObjectId>,
    pub patrol: Rc<MetaBehaviorRoutePatrolStretch>,
}

impl MetaBehaviorRoute {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type: Cell::new(ArrivalMethod::default()),
            ring: Cell::new(ObjectId::default()),
            next_ring: Cell::new(ObjectId::default()),
            home: Cell::new(ObjectId::default()),
            patrol: MetaBehaviorRoutePatrolStretch::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<MetaBehaviorRoute>) {
        self.r#type.set(other.r#type.get());
        self.ring.set(other.ring.get());
        self.next_ring.set(other.next_ring.get());
        self.home.set(other.home.get());
        let path = other.patrol.path.borrow().clone();
        *self.patrol.path.borrow_mut() = path;
        self.patrol.path_end.set(other.patrol.path_end.get());
        self.patrol.path_start.set(other.patrol.path_start.get());
        self.patrol
            .path_direction
            .set(other.patrol.path_direction.get());
    }
}

#[derive(Default)]
pub struct MetaBehaviorRoutePatrolStretch {
    pub this: Weak<Self>,
    pub path: RefCell<Option<Rc<SystemPatrolPath>>>,
    pub path_end: Cell<i32>,
    pub path_start: Cell<i32>,
    pub path_direction: Cell<PathDirection>,
}

impl MetaBehaviorRoutePatrolStretch {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            path: RefCell::new(None),
            path_end: Cell::new(-1),
            path_start: Cell::new(-1),
            path_direction: Cell::new(PathDirection::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
