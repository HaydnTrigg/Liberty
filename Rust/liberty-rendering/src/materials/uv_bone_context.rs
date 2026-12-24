use std::cell::{Cell, RefCell};

use liberty_engine::scene::EngineInstanceRef;

use crate::materials::UVBone;
use glam::Affine3;

pub struct UVBoneContext {
    pub uv_bone: Cell<Option<UVBone>>,
    pub bone_transform: Cell<Affine3>,
    pub bone_instance: RefCell<Option<EngineInstanceRef>>,
}

impl UVBoneContext {
    pub fn new() -> UVBoneContext {
        UVBoneContext {
            uv_bone: Cell::new(None),
            bone_transform: Cell::new(Affine3::IDENTITY),
            bone_instance: RefCell::new(None),
        }
    }
}

impl Default for UVBoneContext {
    fn default() -> Self {
        UVBoneContext::new()
    }
}
