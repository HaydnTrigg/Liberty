use liberty_engine::scene::animation::ScriptInstance;
use liberty_thorn::ThornMotionEvent;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DeformMotion {
    pub this: Weak<Self>,
    pub instance: RefCell<Option<Rc<ScriptInstance>>>,
    pub id: Cell<u32>,
    pub event: RefCell<Option<Rc<ThornMotionEvent>>>,
    pub active: Cell<bool>,
}

impl DeformMotion {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            instance: RefCell::new(Default::default()),
            id: Cell::new(Default::default()),
            event: RefCell::new(Default::default()),
            active: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
