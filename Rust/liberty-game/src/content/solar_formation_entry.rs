use crate::content::SolarKind;
use glam::Affine3;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SolarFormationEntry {
    pub this: Weak<Self>,
    pub required: bool,
    pub transform: Affine3,
    pub kind: SolarKind,
}

impl SolarFormationEntry {
    pub fn new(required: bool, transform: Affine3, kind: SolarKind) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            required,
            transform,
            kind,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
