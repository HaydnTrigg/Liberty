use crate::common::ModelLibraries;
use liberty_engine::scene::ArchetypeLease;
use liberty_engine::scene::EngineArchetype;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ModelCacheEntry {
    pub this: Weak<Self>,
    pub archetype: RefCell<Option<ArchetypeLease>>,
    pub model_materials: RefCell<Option<Rc<ModelLibraries>>>,
}

impl ModelCacheEntry {
    pub fn new(archetype: Option<ArchetypeLease>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype: RefCell::new(archetype),
            model_materials: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equal(&self, other: Option<&Rc<EngineArchetype>>) -> bool {
        match (self.archetype.borrow().as_ref(), other) {
            (Some(archetype), Some(other)) => Rc::ptr_eq(archetype.archetype(), other),
            (None, None) => true,
            _ => false,
        }
    }
}
