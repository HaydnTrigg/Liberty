use std::rc::{Rc, Weak};

use crate::surface_managers::{CompactSurface, CompactSurfaceReader};

pub struct PhysicsSurface {
    this: Weak<PhysicsSurface>,
    pub compact_surface: Rc<CompactSurface>,
}

impl PhysicsSurface {
    fn new(compact_surface: Rc<CompactSurface>) -> Rc<PhysicsSurface> {
        Rc::new_cyclic(|this| PhysicsSurface {
            this: this.clone(),
            compact_surface,
        })
    }

    pub fn rc(&self) -> Rc<PhysicsSurface> {
        self.this.upgrade().unwrap()
    }

    pub fn from_bytes(bytes: &[u8]) -> Rc<PhysicsSurface> {
        PhysicsSurface::new(CompactSurfaceReader::read(bytes))
    }
}
