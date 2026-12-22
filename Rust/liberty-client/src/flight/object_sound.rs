use crate::common::SoundSource;
use liberty_game::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ObjectSound {
    pub this: Weak<Self>,
    pub attacker: Cell<ObjectId>,
    pub source: Rc<dyn SoundSource>,
}

impl ObjectSound {
    pub fn new(attacker: ObjectId, source: Rc<dyn SoundSource>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            attacker: Cell::new(attacker),
            source,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
