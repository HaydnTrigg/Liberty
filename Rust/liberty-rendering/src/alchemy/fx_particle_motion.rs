use glam::Vec3;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct FxParticleMotion {
    pub position: Vec3,
    pub velocity: Vec3,
}
