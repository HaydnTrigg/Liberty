use bytemuck::{Pod, Zeroable};

use crate::fixed_function::WorldTransform;
use crate::numerics::Matrix4x4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, Pod, Zeroable)]
pub(crate) struct TransformConstants {
    pub projection: Matrix4x4,
    pub world: WorldTransform,
}
