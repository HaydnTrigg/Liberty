use super::ChannelObject;
use super::channel_object::ChannelBase;
use crate::scene::JointType;

#[derive(Clone, Debug)]
pub(crate) struct FloatStream {
    pub(crate) last_result: [f32; 1],
    pub(crate) target_joint_type: JointType,
}

impl FloatStream {
    pub(crate) fn new() -> FloatStream {
        FloatStream {
            last_result: [0.0],
            target_joint_type: JointType::None,
        }
    }

    pub(crate) fn interpolate_and_store(
        &mut self,
        base: &ChannelBase,
        base_value: &[f32],
        next_value: &[f32],
        ratio: f32,
    ) {
        let mut destination = self.last_result;
        self.blend(base, &mut destination, base_value, next_value, ratio);
        self.last_result = destination;
    }

    pub(crate) fn blend(
        &self,
        base: &ChannelBase,
        destination: &mut [f32],
        base_value: &[f32],
        next_value: &[f32],
        ratio: f32,
    ) {
        destination[0] = if self.target_joint_type == JointType::Revolute {
            ChannelObject::interpolate_arc(base_value[0], next_value[0], ratio)
        } else {
            ChannelObject::interpolate(base_value[0], next_value[0], ratio)
        };

        destination[0] *= base.weight;
    }
}
