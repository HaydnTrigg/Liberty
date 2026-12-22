use crate::interface::IWindowSetup;
use crate::screens::LoadSaveMode;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LoadSaveSetup {
    pub this: Weak<Self>,
    pub mode: LoadSaveMode,
}

impl LoadSaveSetup {
    pub fn new(mode: LoadSaveMode) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mode,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn mode(&self) -> LoadSaveMode {
        self.mode
    }
}

impl IWindowSetup for LoadSaveSetup {}
