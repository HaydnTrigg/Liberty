use std::cell::Cell;
use std::sync::LazyLock;

use super::{ChannelObject, MotionStack};
use crate::mathematics::{Pose, Quaternion, Vector};

const ORIENTATION_OFFSET: usize = Pose::ORIENTATION_OFFSET as usize;
const FLOAT_COUNT: usize = Pose::FLOAT_COUNT as usize;

static RAMP_TABLE: LazyLock<[f32; 256]> = LazyLock::new(make_ramp);

pub(crate) struct TransitionNode {
    time: Cell<f32>,
    duration: f32,
    inverse_duration: f32,
    remove_source: Cell<bool>,
    special_blend: Cell<bool>,
    start_position: Cell<Vector>,
    source_velocity: Cell<Vector>,
    velocity_change: Cell<Vector>,
}

impl TransitionNode {
    pub(crate) fn new(duration: f32, remove_source: bool) -> TransitionNode {
        TransitionNode {
            time: Cell::new(0.0),
            duration,
            inverse_duration: (1.0 / duration as f64) as f32,
            remove_source: Cell::new(remove_source),
            special_blend: Cell::new(false),
            start_position: Cell::new(Vector::default()),
            source_velocity: Cell::new(Vector::default()),
            velocity_change: Cell::new(Vector::default()),
        }
    }

    pub(crate) fn inverse_duration(&self) -> f32 {
        self.inverse_duration
    }

    pub(crate) fn remove_source(&self) -> bool {
        self.remove_source.get()
    }

    pub(crate) fn set_remove_source(&self, value: bool) {
        self.remove_source.set(value);
    }

    pub(crate) fn special_blend(&self) -> bool {
        self.special_blend.get()
    }

    pub(crate) fn set_special_blend(&self, value: bool) {
        self.special_blend.set(value);
    }

    pub(crate) fn set_start_position(&self, value: Vector) {
        self.start_position.set(value);
    }

    pub(crate) fn source_velocity(&self) -> Vector {
        self.source_velocity.get()
    }

    pub(crate) fn set_source_velocity(&self, value: Vector) {
        self.source_velocity.set(value);
    }

    pub(crate) fn set_velocity_change(&self, value: Vector) {
        self.velocity_change.set(value);
    }

    pub(crate) fn update(&self, seconds: f32) -> i32 {
        self.time.set(self.time.get() + seconds);
        if self.time.get() >= self.duration {
            ChannelObject::ANIMATION_COMPLETE
        } else {
            0
        }
    }

    pub(crate) fn evaluate(&self, destination: &mut [f32], stack: &mut MotionStack) {
        let destination_node = stack.pop();
        let source_node = stack.pop();

        let (Some(source_node), Some(destination_node)) = (source_node, destination_node) else {
            return;
        };

        let mut source_value = [0.0f32; FLOAT_COUNT];
        let mut destination_value = [0.0f32; FLOAT_COUNT];

        source_node.evaluate(&mut source_value, stack);
        destination_node.evaluate(&mut destination_value, stack);

        let time = self.time.get();
        let parameter = if self.duration > 0.0 {
            ((time * self.inverse_duration * 255.0) as f64).floor() as i32
        } else {
            255
        };
        let fraction = ramp(parameter);

        let channel_node = destination_node
            .as_channel()
            .or_else(|| source_node.as_channel());

        if let Some(channel_node) = channel_node {
            let channel = channel_node.channel();

            channel.blend(destination, &source_value, &destination_value, fraction);

            if self.special_blend.get() {
                let options = channel.options();
                let mut position = Vector::from(destination);
                let mut height = 0.0f32;
                if options.translation_blend_x {
                    height = position.x;
                } else if options.translation_blend_y {
                    height = position.y;
                } else if options.translation_blend_z {
                    height = position.z;
                }

                let offset = time
                    * (self.source_velocity.get()
                        + 0.5 * self.velocity_change.get() * self.inverse_duration * time);

                position = self.start_position.get() + offset;

                if options.translation_blend_x {
                    position.x = height;
                } else if options.translation_blend_y {
                    position.y = height;
                } else if options.translation_blend_z {
                    position.z = height;
                }
                position.copy_to(destination);
            }
        } else if let (Some(source_pose), Some(destination_pose)) =
            (source_node.as_pose(), destination_node.as_pose())
        {
            let source_data = source_pose.data();
            let destination_data = destination_pose.data();
            match source_pose.data_size() {
                1 => {
                    destination[0] =
                        ChannelObject::interpolate(source_data[0], destination_data[0], fraction);
                }
                Vector::FLOAT_COUNT => {
                    Vector::lerp(
                        Vector::from(&source_data),
                        Vector::from(&destination_data),
                        fraction,
                    )
                    .copy_to(destination);
                }
                Quaternion::FLOAT_COUNT => {
                    Quaternion::slerp(
                        Quaternion::from(&source_data),
                        Quaternion::from(&destination_data),
                        fraction,
                    )
                    .copy_to(destination);
                }
                Pose::FLOAT_COUNT => {
                    Vector::lerp(
                        Vector::from(&source_data),
                        Vector::from(&destination_data),
                        fraction,
                    )
                    .copy_to(destination);
                    Quaternion::slerp(
                        Quaternion::from(&source_data[ORIENTATION_OFFSET..]),
                        Quaternion::from(&destination_data[ORIENTATION_OFFSET..]),
                        fraction,
                    )
                    .copy_to(&mut destination[ORIENTATION_OFFSET..]);
                }
                _ => {}
            }
        }
    }
}

fn ramp(progress: i32) -> f32 {
    let index = if progress < 0 { 0 } else { progress };
    RAMP_TABLE[if index > 255 { 255 } else { index } as usize]
}

fn make_ramp() -> [f32; 256] {
    let mut ramp = [0.0f32; 256];
    for (step, value) in ramp.iter_mut().enumerate() {
        let angle = (std::f64::consts::PI * step as f64 / 255.0) as f32;
        *value = ((1.0 - (angle as f64).cos()) / 2.0) as f32;
    }
    ramp
}
