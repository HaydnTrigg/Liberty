use super::JointType;
use glam::{Mat3, Vec3};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct HardpointInfo {
    pub r#type: JointType,

    pub point: Vec3,

    pub orientation: Mat3,

    pub axis: Vec3,

    pub min: f32,

    pub max: f32,
}
