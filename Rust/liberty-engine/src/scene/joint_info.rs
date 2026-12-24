use liberty_platform::eq_ignore_case;

use super::JointType;
use crate::mathematics::Pose;
use glam::{Mat3, Vec3};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct JointInfo {
    pub r#type: JointType,

    pub parent_point: Vec3,

    pub child_point: Vec3,

    pub relative_orientation: Mat3,

    pub axis: Vec3,

    pub min0: f32,

    pub max0: f32,

    pub min1: f32,

    pub max1: f32,
}

impl JointInfo {
    pub const FLOAT_COUNT: i32 = 22;

    pub fn min2(&self) -> f32 {
        self.axis.x
    }

    pub fn set_min2(&mut self, value: f32) {
        self.axis.x = value;
    }

    pub fn max2(&self) -> f32 {
        self.axis.y
    }

    pub fn set_max2(&mut self, value: f32) {
        self.axis.y = value;
    }

    pub fn state_vector_size(&self) -> i32 {
        Self::get_state_vector_size(self.r#type)
    }

    pub fn get_state_vector_size(r#type: JointType) -> i32 {
        match r#type {
            JointType::Revolute => 1,
            JointType::Prismatic => 1,
            JointType::Cylindrical => 2,
            JointType::Translational => 3,
            JointType::Spherical => 4,
            JointType::Loose => Pose::FLOAT_COUNT,
            _ => 0,
        }
    }

    pub fn get_type_from_name(name: &str) -> JointType {
        if names_match(name, "Fix") {
            return JointType::Fixed;
        }
        if names_match(name, "Pris") {
            return JointType::Prismatic;
        }
        if names_match(name, "Rev") {
            return JointType::Revolute;
        }
        if names_match(name, "Cyl") {
            return JointType::Cylindrical;
        }
        if names_match(name, "Sphere") {
            return JointType::Spherical;
        }
        if names_match(name, "Trans") {
            return JointType::Translational;
        }
        if names_match(name, "Loose") {
            return JointType::Loose;
        }
        JointType::None
    }

    pub fn copy_to(&self, floats: &mut [f32]) {
        self.parent_point.write_to_slice(floats);
        self.child_point.write_to_slice(&mut floats[3..]);
        self.relative_orientation
            .transpose()
            .write_cols_to_slice(&mut floats[6..]);
        self.axis.write_to_slice(&mut floats[15..]);
        floats[18] = self.min0;
        floats[19] = self.max0;
        floats[20] = self.min1;
        floats[21] = self.max1;
    }
}

fn names_match(name: &str, type_name: &str) -> bool {
    eq_ignore_case(name, type_name)
}
