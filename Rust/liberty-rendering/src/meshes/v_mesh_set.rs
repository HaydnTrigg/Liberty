use std::cell::RefCell;
use std::rc::Rc;

use crate::meshes::VMeshEntry;

pub struct VMeshSet {
    meshes: RefCell<Vec<Rc<VMeshEntry>>>,
}

impl VMeshSet {
    pub fn none() -> VMeshSet {
        VMeshSet {
            meshes: RefCell::new(Vec::new()),
        }
    }

    pub(crate) fn new(meshes: Vec<Rc<VMeshEntry>>) -> VMeshSet {
        VMeshSet {
            meshes: RefCell::new(meshes),
        }
    }

    pub fn is_empty(&self) -> bool {
        self.meshes.borrow().is_empty()
    }

    pub fn dispose(&self) {
        let meshes = std::mem::take(&mut *self.meshes.borrow_mut());
        for mesh in meshes.iter() {
            mesh.release();
        }
    }
}
