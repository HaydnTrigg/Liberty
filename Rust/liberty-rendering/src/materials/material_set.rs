use std::cell::RefCell;
use std::rc::{Rc, Weak};

use crate::materials::MaterialLibrary;

struct MaterialSetData {
    library: RefCell<Option<Weak<MaterialLibrary>>>,
    materials: Vec<u32>,
}

#[derive(Clone)]
pub struct MaterialSet(Rc<MaterialSetData>);

thread_local! {
    static NONE: MaterialSet = MaterialSet::new(None, Vec::new());
}

impl MaterialSet {
    pub fn none() -> MaterialSet {
        NONE.with(|none| none.clone())
    }

    pub(crate) fn new(library: Option<Weak<MaterialLibrary>>, materials: Vec<u32>) -> MaterialSet {
        MaterialSet(Rc::new(MaterialSetData {
            library: RefCell::new(library),
            materials,
        }))
    }

    pub(crate) fn materials(&self) -> &[u32] {
        &self.0.materials
    }

    pub fn dispose(&self) {
        let library = self.0.library.borrow_mut().take();
        if let Some(library) = library.and_then(|library| library.upgrade()) {
            library.release(self);
        }
    }
}

impl PartialEq for MaterialSet {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for MaterialSet {}
