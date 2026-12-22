use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StateMachineState {
    pub this: Weak<Self>,
    pub current_state: Cell<i32>,
    pub next_state: Cell<i32>,
    pub state_change_pending: Cell<bool>,
}

impl StateMachineState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            current_state: Cell::new(Default::default()),
            next_state: Cell::new(Default::default()),
            state_change_pending: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
