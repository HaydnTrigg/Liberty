use glam::Vec3;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct DfmPoint {
    pub position: Vec3,

    pub normal: Vec3,
}
