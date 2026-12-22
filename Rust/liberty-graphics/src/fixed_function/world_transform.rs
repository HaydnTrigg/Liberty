use bytemuck::{Pod, Zeroable};

use crate::numerics::Matrix4x4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, Pod, Zeroable)]
pub(crate) struct WorldTransform {
    pub world_view: Matrix4x4,
    pub normal: Matrix4x4,
}
