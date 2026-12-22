use std::cell::{Cell, RefCell};

use liberty_engine::mathematics::Transform;
use liberty_engine::scene::EngineInstanceRef;

use crate::materials::UVBone;

pub struct UVBoneContext {
    pub uv_bone: Cell<Option<UVBone>>,
    pub bone_transform: Cell<Transform>,
    pub bone_instance: RefCell<Option<EngineInstanceRef>>,
}

impl UVBoneContext {
    pub fn new() -> UVBoneContext {
        UVBoneContext {
            uv_bone: Cell::new(None),
            bone_transform: Cell::new(Transform::identity()),
            bone_instance: RefCell::new(None),
        }
    }
}

impl Default for UVBoneContext {
    fn default() -> Self {
        UVBoneContext::new()
    }
}
