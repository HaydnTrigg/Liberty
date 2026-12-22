use crate::common::MessageRouter;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MessageHandlerState {
    pub this: Weak<Self>,
    pub router: Rc<dyn MessageRouter>,
    pub id: Cell<u32>,
}

impl MessageHandlerState {
    pub fn new(router: &Rc<dyn MessageRouter>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            router: router.clone(),
            id: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
