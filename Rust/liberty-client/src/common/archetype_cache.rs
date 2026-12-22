use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ARCHETYPE_CACHE_INSTANCE: Rc<ArchetypeCache> = ArchetypeCache::initial_instance();
}

#[derive(Default)]
pub struct ArchetypeCache {
    pub this: Weak<Self>,
    pub materials: RefCell<Vec<Option<Rc<ModelLibraries>>>>,
    pub count: Cell<i32>,
}

impl ArchetypeCache {
    pub const MAX_ENTRIES: i32 = 256;
    fn initial_instance() -> Rc<ArchetypeCache> {
        Self::new()
    }
    pub fn instance() -> Rc<ArchetypeCache> {
        ARCHETYPE_CACHE_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            materials: RefCell::new(vec![None; Self::MAX_ENTRIES as usize]),
            count: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset(&self) {
        self.materials.borrow_mut().fill(None);
        self.count.set(0);
    }
    pub fn release(&self) {
        for entry_index in 0..self.count.get() as usize {
            let mut library = self.materials.borrow_mut()[entry_index].take();
            ModelLibraryRegister::release(&mut library);
        }
        self.reset();
    }
}
