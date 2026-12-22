use crate::common::RoomId;
use crate::content::Fixture;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionBaseRoom {
    pub this: Weak<Self>,
    pub room: Cell<RoomId>,
    pub character_density: Cell<i32>,
    pub fixtures: RefCell<Vec<Rc<Fixture>>>,
}

impl MissionBaseRoom {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            room: Cell::new(Default::default()),
            character_density: Cell::new(Default::default()),
            fixtures: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
