use bytemuck::{Pod, Zeroable};
use glam::{Quat, Vec3};

/** One instance of a mesh that is drawn many times in a single call. */
#[derive(Clone, Copy, Debug)]
pub struct Instance {
    /** Relative to the object transform. */
    pub position: Vec3,
    pub rotation: Quat,
    pub alpha: f32,
}

impl Default for Instance {
    fn default() -> Self {
        Self {
            position: Vec3::ZERO,
            rotation: Quat::IDENTITY,
            alpha: 1.0,
        }
    }
}

/** The instance as the shader gets it, along with defaults for whatever the vertex format leaves out. */
#[repr(C)]
#[derive(Clone, Copy, Pod, Zeroable)]
pub(crate) struct InstanceData {
    normal: [f32; 3],
    diffuse: u32,
    specular: u32,
    texture: [f32; 4],
    position: [f32; 3],
    alpha: f32,
    rotation: [f32; 4],
}

impl InstanceData {
    pub const SIZE: u64 = size_of::<Self>() as u64;
    pub const NORMAL: u64 = 0;
    pub const DIFFUSE: u64 = 12;
    pub const SPECULAR: u64 = 16;
    pub const TEXTURE: u64 = 20;
    pub const POSITION_AND_ALPHA: u64 = 36;
    pub const ROTATION: u64 = 52;

    pub fn new(instance: &Instance) -> Self {
        Self {
            normal: [0.0; 3],
            diffuse: 0xFFFFFFFF,
            specular: 0,
            texture: [0.0; 4],
            position: instance.position.to_array(),
            alpha: instance.alpha,
            rotation: instance.rotation.to_array(),
        }
    }
}
