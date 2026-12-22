use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterScript {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub id: Cell<u32>,
    pub reference_count: Cell<i32>,
    pub path: String,
}

impl CharacterScript {
    pub fn new(name: String, id: u32, path: String) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(name),
            id: Cell::new(id),
            reference_count: Cell::new(0),
            path,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
