use liberty_engine::mathematics::Vector;
use liberty_platform::VertexFormat;
use std::any::Any;

pub trait IPrimitiveVertex: Any {
    fn fvf_vertex_type_flags() -> VertexFormat
    where
        Self: Sized;
    fn position(&self) -> Vector;
    fn set_position(&mut self, value: Vector);
    fn b(&self) -> u8;
    fn set_b(&mut self, value: u8);
    fn g(&self) -> u8;
    fn set_g(&mut self, value: u8);
    fn r(&self) -> u8;
    fn set_r(&mut self, value: u8);
    fn a(&self) -> u8;
    fn set_a(&mut self, value: u8);
    fn u(&self) -> f32;
    fn set_u(&mut self, value: f32);
    fn v(&self) -> f32;
    fn set_v(&mut self, value: f32);
}
