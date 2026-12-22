#[derive(Clone, Copy, Default)]
pub struct PacketVector {
    pub x: f32,
    pub y: f32,
    pub z: f32,
}

impl PacketVector {
    pub fn new(x: f32, y: f32, z: f32) -> Self {
        Self { x, y, z }
    }
}
