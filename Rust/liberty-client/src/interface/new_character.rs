use liberty_game::server::NewCharacterRequest;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NewCharacter {
    pub this: Weak<Self>,
    pub request: RefCell<Rc<NewCharacterRequest>>,
}

impl NewCharacter {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            request: RefCell::new(NewCharacterRequest::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
