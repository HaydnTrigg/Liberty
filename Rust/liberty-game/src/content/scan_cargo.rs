use crate::common::ArchetypeId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ScanCargo {
    pub this: Weak<Self>,
    pub archetype: Cell<ArchetypeId>,
    pub level: Cell<i32>,
}

impl ScanCargo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype: Cell::new(Default::default()),
            level: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equals(&self, other: Option<&Rc<ScanCargo>>) -> bool {
        match other {
            Some(other) => {
                self.archetype.get() == other.archetype.get()
                    && self.level.get() == other.level.get()
            }
            None => false,
        }
    }
}
