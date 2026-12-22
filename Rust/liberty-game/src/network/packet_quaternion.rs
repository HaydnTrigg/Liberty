#[derive(Clone, Copy, Default)]
pub struct PacketQuaternion {
    pub w: f32,
    pub x: f32,
    pub y: f32,
    pub z: f32,
}

impl PacketQuaternion {
    pub fn new() -> Self {
        Self {
            w: 1.0,
            x: Default::default(),
            y: Default::default(),
            z: Default::default(),
        }
    }
    pub fn new_f32_f32_f32_f32(w: f32, x: f32, y: f32, z: f32) -> Self {
        Self { w, x, y, z }
    }
}
