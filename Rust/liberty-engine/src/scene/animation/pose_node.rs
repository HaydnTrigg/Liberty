use std::cell::{RefCell, RefMut};

use super::{MotionStack, Target, TargetType};
use crate::mathematics::{Matrix3, Pose, Quaternion, Vector};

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
                    .map_or(Vector::default(), |instance| instance.position())
                    .copy_to(&mut data);
                let live = target.live_instance();
                Quaternion::from_matrix(
                    live.as_ref()
                        .map_or(Matrix3::identity(), |instance| instance.orientation()),
                )
                .copy_to(&mut data[ORIENTATION_OFFSET..]);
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

    pub(crate) fn get_translation(&self, _interval: f32) -> Vector {
        Vector::new(0.0, 0.0, 0.0)
    }
}
