use crate::bases::ScriptEventSound;
use crate::common::SoundSource;
use liberty_thorn::ThornSoundEvent;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ScriptSound {
    pub this: Weak<Self>,
    pub event_sound: Rc<ScriptEventSound>,
    pub event: Rc<ThornSoundEvent>,
    pub instance: RefCell<Option<Rc<dyn SoundSource>>>,
    pub loaded: Cell<bool>,
}

impl ScriptSound {
    pub fn new(event: Rc<ThornSoundEvent>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            event_sound: ScriptEventSound::new(),
            event,
            instance: RefCell::new(None),
            loaded: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
