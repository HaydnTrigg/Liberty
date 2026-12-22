use crate::flight::ClientGameObject;
use crate::flight::ObjectDatabase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LargeObjects {
    pub this: Weak<Self>,
    pub index: Cell<i32>,
}

impl LargeObjects {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            index: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn current(&self) -> Option<Rc<dyn ClientGameObject>> {
        ObjectDatabase::with_large_objects(|objects| {
            objects.borrow().get(self.index.get() as usize).cloned()
        })
    }
    pub fn first(&self) -> Option<Rc<dyn ClientGameObject>> {
        self.index.set(0);
        self.current()
    }
    pub fn next(&self) -> Option<Rc<dyn ClientGameObject>> {
        self.index.set(self.index.get() + 1);
        self.current()
    }
}
