use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RoomScriptList {
    pub this: Weak<Self>,
    pub names: RefCell<Vec<Option<String>>>,
    pub r#loop: RefCell<Vec<bool>>,
    pub count: Cell<i32>,
}

impl RoomScriptList {
    pub const CAPACITY: i32 = 16;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            names: RefCell::new(vec![None; Self::CAPACITY as usize]),
            r#loop: RefCell::new(vec![false; Self::CAPACITY as usize]),
            count: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
