use crate::interface::IWindowSetup;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PreferencesSetup {
    pub this: Weak<Self>,
    pub in_game: bool,
}

impl PreferencesSetup {
    pub fn new(in_game: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            in_game,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn in_game(&self) -> bool {
        self.in_game
    }
}

impl IWindowSetup for PreferencesSetup {}
