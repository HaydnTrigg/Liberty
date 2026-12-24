use std::cell::RefCell;

use glam::Affine3;
use liberty_engine::scene::{ArchetypeLease, EngineArchetypeRef};

pub struct BoneArchetype {
    lease: RefCell<Option<ArchetypeLease>>,
    bone_to_root: Affine3,
}

impl BoneArchetype {
    pub fn new(lease: Option<ArchetypeLease>, bone_to_root: Affine3) -> BoneArchetype {
        BoneArchetype {
            lease: RefCell::new(lease),
            bone_to_root,
        }
    }

    pub fn archetype(&self) -> Option<EngineArchetypeRef> {
        self.lease
            .borrow()
            .as_ref()
            .map(|lease| lease.archetype().clone())
    }

    pub fn bone_to_root(&self) -> Affine3 {
        self.bone_to_root
    }

    pub(crate) fn dispose_lease(&self) {
        if let Some(lease) = self.lease.borrow_mut().as_mut() {
            lease.dispose();
        }
    }
}
