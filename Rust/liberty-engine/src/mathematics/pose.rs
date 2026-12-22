use super::{Quaternion, Vector};

pub struct Pose;

impl Pose {
    pub const ORIENTATION_OFFSET: i32 = Vector::FLOAT_COUNT;

    pub const FLOAT_COUNT: i32 = Vector::FLOAT_COUNT + Quaternion::FLOAT_COUNT;
}
