use liberty_engine::mathematics::Vector;
use liberty_game::common::ObjectId;
use liberty_game::common::SystemId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerWaypoint {
    pub this: Weak<Self>,
    pub position: Cell<Vector>,
    pub system_id: Cell<SystemId>,
    pub object_id: Cell<ObjectId>,
    pub number: Cell<i32>,
}

impl PlayerWaypoint {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            system_id: Cell::new(Default::default()),
            object_id: Cell::new(Default::default()),
            number: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<PlayerWaypoint>) {
        self.position.set(other.position.get());
        self.system_id.set(other.system_id.get());
        self.object_id.set(other.object_id.get());
        self.number.set(other.number.get());
    }
}
