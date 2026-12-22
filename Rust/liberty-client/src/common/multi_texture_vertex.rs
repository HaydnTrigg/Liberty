use crate::common::IPrimitiveVertex;
use bytemuck::Pod;
use bytemuck::Zeroable;
use liberty_engine::mathematics::Vector;
use liberty_platform::VertexFormat;

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct MultiTextureVertex {
    pub position: Vector,
    pub b: u8,
    pub g: u8,
    pub r: u8,
    pub a: u8,
    pub u: f32,
    pub v: f32,
    pub second_u: f32,
    pub second_v: f32,
}

impl MultiTextureVertex {
    pub const FORMAT: VertexFormat = VertexFormat(578);
}

impl IPrimitiveVertex for MultiTextureVertex {
    fn fvf_vertex_type_flags() -> VertexFormat
    where
        Self: Sized,
    {
        MultiTextureVertex::FORMAT
    }
    fn position(&self) -> Vector {
        self.position
    }
    fn set_position(&mut self, value: Vector) {
        self.position = value;
    }
    fn b(&self) -> u8 {
        self.b
    }
    fn set_b(&mut self, value: u8) {
        self.b = value;
    }
    fn g(&self) -> u8 {
        self.g
    }
    fn set_g(&mut self, value: u8) {
        self.g = value;
    }
    fn r(&self) -> u8 {
        self.r
    }
    fn set_r(&mut self, value: u8) {
        self.r = value;
    }
    fn a(&self) -> u8 {
        self.a
    }
    fn set_a(&mut self, value: u8) {
        self.a = value;
    }
    fn u(&self) -> f32 {
        self.u
    }
    fn set_u(&mut self, value: f32) {
        self.u = value;
    }
    fn v(&self) -> f32 {
        self.v
    }
    fn set_v(&mut self, value: f32) {
        self.v = value;
    }
}
