use crate::common::IdString;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterDensity {
    pub this: Weak<Self>,
    pub most_ships: Cell<i32>,
    pub ship_class: Cell<IdString>,
}

impl EncounterDensity {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            most_ships: Cell::new(Default::default()),
            ship_class: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
