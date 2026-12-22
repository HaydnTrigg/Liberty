use crate::common::ClientId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RoomUser {
    pub this: Weak<Self>,
    pub client: Cell<ClientId>,
    pub user: Cell<u32>,
    pub count: Cell<i32>,
}

impl RoomUser {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            client: Cell::new(Default::default()),
            user: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
