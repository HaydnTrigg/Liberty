use crate::content::SolarKind;
use liberty_engine::mathematics::Transform;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SolarFormationEntry {
    pub this: Weak<Self>,
    pub required: bool,
    pub transform: Transform,
    pub kind: SolarKind,
}

impl SolarFormationEntry {
    pub fn new(required: bool, transform: Transform, kind: SolarKind) -> Rc<Self> {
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
