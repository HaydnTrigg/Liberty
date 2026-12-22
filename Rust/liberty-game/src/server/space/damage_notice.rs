use crate::common::DamageCause;
use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DamageNotice {
    pub this: Weak<Self>,
    pub object: Cell<ObjectId>,
    pub cause: Cell<DamageCause>,
    pub damage: Cell<f32>,
}

impl DamageNotice {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Cell::new(Default::default()),
            cause: Cell::new(Default::default()),
            damage: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
