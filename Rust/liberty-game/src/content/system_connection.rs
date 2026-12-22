use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ConnectionType;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SystemConnection {
    pub this: Weak<Self>,
    pub object: Cell<ObjectId>,
    pub r#type: Cell<ConnectionType>,
    pub position: Cell<Vector>,
    pub system: Cell<SystemId>,
    pub destination: Cell<ObjectId>,
}

impl SystemConnection {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Cell::new(Default::default()),
            r#type: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            destination: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
