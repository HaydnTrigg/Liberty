use crate::flight::LodLevel;
use liberty_engine::cameras::Visibility;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ObjectLod {
    pub this: Weak<Self>,
    pub visibility: Cell<Visibility>,
    pub level: Cell<LodLevel>,
}

impl ObjectLod {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            visibility: Cell::new(Default::default()),
            level: Cell::new(Default::default()),
        })
    }
    pub fn new_visibility_level(visibility: Visibility, level: LodLevel) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            visibility: Cell::new(visibility),
            level: Cell::new(level),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ObjectLod> {
        let copy = Self::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ObjectLod>) {
        self.visibility.set(other.visibility.get());
        self.level.set(other.level.get());
    }
}
