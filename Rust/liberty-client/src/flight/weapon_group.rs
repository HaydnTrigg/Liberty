use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WeaponGroup {
    pub this: Weak<Self>,
    pub hardpoints: RefCell<Vec<String>>,
    pub id: Cell<i32>,
}

impl WeaponGroup {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hardpoints: RefCell::new(Default::default()),
            id: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
