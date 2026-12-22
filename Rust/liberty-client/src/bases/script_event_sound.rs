use crate::bases::ThornSound;
use crate::common::ArchetypeClientSoundArchetype;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ScriptEventSound {
    pub this: Weak<Self>,
    pub archetype: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub entity: RefCell<Option<Rc<ThornSound>>>,
    pub end: Cell<u32>,
    pub r#loop: Cell<bool>,
    pub spatial: Cell<bool>,
}

impl ScriptEventSound {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype: RefCell::new(Default::default()),
            entity: RefCell::new(Default::default()),
            end: Cell::new(Default::default()),
            r#loop: Cell::new(Default::default()),
            spatial: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_archetype(&self) -> Rc<dyn ArchetypeClientSoundArchetype> {
        self.archetype
            .borrow()
            .clone()
            .expect("The event has no sound archetype.")
    }
    pub fn copy_from(&self, other: &Rc<ScriptEventSound>) {
        *self.archetype.borrow_mut() = other.archetype.borrow().clone();
        *self.entity.borrow_mut() = other.entity.borrow().clone();
        self.end.set(other.end.get());
        self.r#loop.set(other.r#loop.get());
        self.spatial.set(other.spatial.get());
    }
}
