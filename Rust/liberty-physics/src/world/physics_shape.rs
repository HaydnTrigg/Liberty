use std::rc::{Rc, Weak};

use crate::surface_managers::{PartPresence, PolygonSurfaceManager};
use crate::utility::WeakLink;
use crate::world::{IPhysicsObjectUser, PhysicsSurface};

pub struct PhysicsShape {
    this: Weak<PhysicsShape>,
    pub surface_manager: Rc<PolygonSurfaceManager>,
    user: WeakLink<dyn IPhysicsObjectUser>,
}

impl PhysicsShape {
    pub fn new(
        surface: &Rc<PhysicsSurface>,
        user: &Rc<dyn IPhysicsObjectUser>,
    ) -> Rc<PhysicsShape> {
        Rc::new_cyclic(|this: &Weak<PhysicsShape>| {
            let mask: Rc<dyn PartPresence> = Rc::new(PhysicsShapeMask {
                shape: this.clone(),
            });
            PhysicsShape {
                this: this.clone(),
                surface_manager: PolygonSurfaceManager::new_masked(&surface.compact_surface, mask),
                user: WeakLink::new(user),
            }
        })
    }

    pub fn rc(&self) -> Rc<PhysicsShape> {
        self.this.upgrade().unwrap()
    }
}

impl PartPresence for PhysicsShape {
    fn part_present(&self, part: u32) -> bool {
        self.user.get().has_part(part)
    }
}

struct PhysicsShapeMask {
    shape: Weak<PhysicsShape>,
}

impl PartPresence for PhysicsShapeMask {
    fn part_present(&self, part: u32) -> bool {
        self.shape
            .upgrade()
            .expect("The physics shape no longer exists.")
            .part_present(part)
    }
}
