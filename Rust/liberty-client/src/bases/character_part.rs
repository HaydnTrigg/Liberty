use liberty_engine::scene::EngineInstance;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterPart {
    pub this: Weak<Self>,
    pub name: RefCell<Option<String>>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub used: Cell<bool>,
}

impl CharacterPart {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(Default::default()),
            instance: RefCell::new(Default::default()),
            used: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        *self.instance.borrow_mut() = None;
        self.used.set(false);
    }
}
