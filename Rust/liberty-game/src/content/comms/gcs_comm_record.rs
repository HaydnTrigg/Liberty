use crate::common::ObjectId;
use crate::common::SystemId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsCommRecord {
    pub this: Weak<Self>,
    pub system: SystemId,
    pub sender: ObjectId,
    pub receiver: ObjectId,
    pub line: u32,
    pub elapsed: Cell<f32>,
    pub duration: f32,
}

impl GcsCommRecord {
    pub fn new(
        system: SystemId,
        sender: ObjectId,
        receiver: ObjectId,
        line: u32,
        duration: f32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system,
            sender,
            receiver,
            line,
            elapsed: Cell::new(Default::default()),
            duration,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
