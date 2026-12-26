use super::{JointInfo, JointType};
use crate::mathematics::Pose;
use glam::{Affine3, Mat3, Quat, Vec3};

const FIRST_VARIABLE: usize = 0;
const SECOND_VARIABLE: usize = 1;
const THIRD_VARIABLE: usize = 2;
const ORIENTATION_OFFSET: usize = Pose::ORIENTATION_OFFSET as usize;
const FLOAT_COUNT: usize = Pose::FLOAT_COUNT as usize;

#[derive(Clone, Debug)]
pub struct InstanceJoint {
    state: [f32; FLOAT_COUNT],
    pub info: JointInfo,
    dirty: bool,
}

impl Default for InstanceJoint {
    fn default() -> Self {
        Self::new()
    }
}

impl InstanceJoint {
    pub fn new() -> InstanceJoint {
        let mut state = [0.0; FLOAT_COUNT];
        state[ORIENTATION_OFFSET] = 1.0;
        InstanceJoint {
            state,
            info: JointInfo::default(),
            dirty: true,
        }
    }

    pub fn dirty(&self) -> bool {
        self.dirty
    }

    pub fn set_info(&mut self, info: &JointInfo) {
        self.dirty = true;
        self.info = *info;
    }

    pub fn get_transform(&mut self, transform: &mut Affine3, force: bool) -> bool {
        if !self.dirty && !force {
            return false;
        }
        self.dirty = false;

        let info = &self.info;
        match info.r#type {
            JointType::Fixed => {
                transform.matrix3 = info.relative_orientation;
                transform.translation = info.child_point;
            }
            JointType::Prismatic => {
                transform.matrix3 = info.relative_orientation;
                transform.translation = (info.parent_point
                    + info.axis * self.state[FIRST_VARIABLE])
                    - transform.matrix3 * info.child_point;
            }
            JointType::Revolute => {
                transform.matrix3 = Mat3::from_quat(Quat::from_axis_angle(
                    info.axis.normalize(),
                    self.state[FIRST_VARIABLE],
                )) * info.relative_orientation;
                transform.translation = info.parent_point - transform.matrix3 * info.child_point;
            }
            JointType::Cylindrical => {
                transform.matrix3 = info.relative_orientation
                    * Mat3::from_quat(Quat::from_axis_angle(
                        info.axis.normalize(),
                        self.state[SECOND_VARIABLE],
                    ));
                transform.translation = (info.parent_point
                    + info.axis * self.state[FIRST_VARIABLE])
                    - transform.matrix3 * info.child_point;
            }
            JointType::Spherical => {
                transform.matrix3 =
                    Mat3::from_quat(self.rotation().normalize()) * info.relative_orientation;
                transform.translation = info.parent_point - transform.matrix3 * info.child_point;
            }
            JointType::Translational => {
                transform.matrix3 = info.relative_orientation;
                transform.translation = info.child_point + self.position();
            }
            JointType::Loose => {
                transform.matrix3 =
                    Mat3::from_quat(self.rotation().normalize()) * info.relative_orientation;
                transform.translation = info.child_point + self.position();
            }
            JointType::None => return false,
        }
        true
    }

    pub fn set_state_vector(&mut self, values: &[f32]) {
        self.dirty = true;
        match self.info.r#type {
            JointType::Revolute | JointType::Prismatic => {
                self.state[FIRST_VARIABLE] = if self.info.min0 > values[0] {
                    self.info.min0
                } else if self.info.max0 < values[0] {
                    self.info.max0
                } else {
                    values[0]
                };
            }
            JointType::Cylindrical => {
                self.state[FIRST_VARIABLE] = values[0];
                self.state[SECOND_VARIABLE] = values[1];
            }
            JointType::Spherical => {
                let count = 4_usize;
                self.state[ORIENTATION_OFFSET..ORIENTATION_OFFSET + count]
                    .copy_from_slice(&values[..count]);
            }
            JointType::Translational => {
                let count = 3_usize;
                self.state[..count].copy_from_slice(&values[..count]);
            }
            JointType::Loose => {
                self.state.copy_from_slice(&values[..FLOAT_COUNT]);
            }
            _ => {}
        }
    }

    pub fn get_state_vector(&self, values: &mut [f32]) {
        match self.info.r#type {
            JointType::Revolute | JointType::Prismatic => {
                values[0] = self.state[FIRST_VARIABLE];
            }
            JointType::Cylindrical => {
                values[0] = self.state[FIRST_VARIABLE];
                values[1] = self.state[SECOND_VARIABLE];
            }
            JointType::Spherical => {
                let count = 4_usize;
                values[..count]
                    .copy_from_slice(&self.state[ORIENTATION_OFFSET..ORIENTATION_OFFSET + count]);
            }
            JointType::Translational => {
                let count = 3_usize;
                values[..count].copy_from_slice(&self.state[..count]);
            }
            JointType::Loose => {
                values[..FLOAT_COUNT].copy_from_slice(&self.state);
            }
            _ => {}
        }
    }

    fn rotation(&self) -> Quat {
        Quat::from_xyzw(
            self.state[ORIENTATION_OFFSET + 1],
            self.state[ORIENTATION_OFFSET + 2],
            self.state[ORIENTATION_OFFSET + 3],
            self.state[ORIENTATION_OFFSET],
        )
    }

    fn position(&self) -> Vec3 {
        Vec3::new(
            self.state[FIRST_VARIABLE],
            self.state[SECOND_VARIABLE],
            self.state[THIRD_VARIABLE],
        )
    }
}
