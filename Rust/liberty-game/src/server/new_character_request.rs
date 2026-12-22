use crate::common::BaseId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NewCharacterRequest {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub nickname: Cell<u32>,
    pub base_2: Cell<BaseId>,
    pub package: Cell<u32>,
    pub pilot: Cell<u32>,
}

impl NewCharacterRequest {
    pub const MAX_NAME_LENGTH: i32 = 23;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new("".to_string()),
            nickname: Cell::new(Default::default()),
            base_2: Cell::new(Default::default()),
            package: Cell::new(Default::default()),
            pilot: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
