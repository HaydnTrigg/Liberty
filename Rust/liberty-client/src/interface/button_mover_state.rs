use crate::interface::IButtonMoverMove;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ButtonMoverState {
    pub this: Weak<Self>,
    pub moves: RefCell<Vec<Rc<IButtonMoverMove>>>,
    pub elapsed: Cell<f32>,
    pub moving: Cell<bool>,
    pub duration: Cell<f32>,
}

impl ButtonMoverState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
