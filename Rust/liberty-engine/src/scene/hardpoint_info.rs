use super::JointType;
use crate::mathematics::{Matrix3, Vector};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct HardpointInfo {
    pub r#type: JointType,

    pub point: Vector,

    pub orientation: Matrix3,

    pub axis: Vector,

    pub min: f32,

    pub max: f32,
}
