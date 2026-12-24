use glam::Vec3;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct FxSphere {
    pub center: Vec3,
    pub radius: f32,
}

impl FxSphere {
    pub fn new(center: Vec3, radius: f32) -> FxSphere {
        FxSphere { center, radius }
    }
}
