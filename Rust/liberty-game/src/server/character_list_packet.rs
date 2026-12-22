use crate::server::CharacterSetCharacterInfo;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterListPacket {
    pub this: Weak<Self>,
    pub characters: RefCell<Vec<Rc<CharacterSetCharacterInfo>>>,
    pub failed_saves: Cell<u32>,
}

impl CharacterListPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            characters: RefCell::new(Default::default()),
            failed_saves: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
