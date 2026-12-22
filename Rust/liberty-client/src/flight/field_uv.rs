use bytemuck::Pod;
use bytemuck::Zeroable;

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct FieldUv {
    pub u: f32,
    pub v: f32,
}
