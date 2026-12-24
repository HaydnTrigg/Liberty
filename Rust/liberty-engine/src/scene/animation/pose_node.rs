use std::cell::{RefCell, RefMut};

use super::{MotionStack, Target, TargetType};
use crate::mathematics::{Pose, quat_to_wxyz};
use glam::{Mat3, Quat, Vec3};

const ORIENTATION_OFFSET: usize = Pose::ORIENTATION_OFFSET as usize;
const FLOAT_COUNT: usize = Pose::FLOAT_COUNT as usize;

pub(crate) struct PoseNode {
    data_size: i32,
    data: RefCell<[f32; FLOAT_COUNT]>,
}

impl PoseNode {
    pub(crate) fn new(target: &Target) -> PoseNode {
        let mut data_size = 0;
        let mut data = [0.0f32; FLOAT_COUNT];
        match target.r#type {
            TargetType::Joint => {
                if let Some(instance) = &target.instance
                    && let Some(info) = instance.joint_info()
                {
                    data_size = info.state_vector_size();
                    instance.get_joint_state(&mut data);
                }
            }
            TargetType::Object => {
                data_size = Pose::FLOAT_COUNT;
                let live = target.live_instance();
                live.as_ref()
                    .map_or(Vec3::default(), |instance| instance.position())
                    .write_to_slice(&mut data);
                let live = target.live_instance();
                quat_to_wxyz(
                    Quat::from_mat3(
                        &live
                            .as_ref()
                            .map_or(Mat3::IDENTITY, |instance| instance.orientation()),
                    ),
                    &mut data[ORIENTATION_OFFSET..],
                );
            }
            TargetType::Event => {}
        }
        PoseNode {
            data_size,
            data: RefCell::new(data),
        }
    }

    pub(crate) fn data_size(&self) -> i32 {
        self.data_size
    }

    pub(crate) fn data(&self) -> [f32; FLOAT_COUNT] {
        *self.data.borrow()
    }

    pub(crate) fn data_mut(&self) -> RefMut<'_, [f32; FLOAT_COUNT]> {
        self.data.borrow_mut()
    }

    pub(crate) fn update(&self, _seconds: f32) -> i32 {
        0
    }

    pub(crate) fn evaluate(&self, destination: &mut [f32], _stack: &mut MotionStack) {
        if self.data_size != 0 {
            let size = self.data_size as usize;
            destination[..size].copy_from_slice(&self.data.borrow()[..size]);
        }
    }

    pub(crate) fn get_translation(&self, _interval: f32) -> Vec3 {
        Vec3::new(0.0, 0.0, 0.0)
    }
}
