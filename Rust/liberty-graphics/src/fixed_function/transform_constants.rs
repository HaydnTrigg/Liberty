use bytemuck::{Pod, Zeroable};

use crate::fixed_function::WorldTransform;
use glam::Mat4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, Pod, Zeroable)]
pub(crate) struct TransformConstants {
    pub projection: Mat4,
    pub world: WorldTransform,
}
