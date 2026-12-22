use crate::server::ChatId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ChatMessage {
    pub this: Weak<Self>,
    pub sender: ChatId,
    pub recipient: Cell<ChatId>,
    pub rdl: RefCell<Option<Vec<u8>>>,
    pub size: Cell<u32>,
    pub changed: Cell<bool>,
}

impl ChatMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            sender: Default::default(),
            recipient: Cell::new(Default::default()),
            rdl: RefCell::new(Default::default()),
            size: Cell::new(Default::default()),
            changed: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
