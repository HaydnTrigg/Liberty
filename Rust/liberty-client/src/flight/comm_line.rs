use crate::common::ArchetypeClientSoundArchetype;
use crate::common::SoundSource;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CommLine {
    pub this: Weak<Self>,
    pub sound: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub loaded: Cell<bool>,
    pub source: RefCell<Option<Rc<dyn SoundSource>>>,
}

impl CommLine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            sound: RefCell::new(Default::default()),
            loaded: Cell::new(Default::default()),
            source: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
