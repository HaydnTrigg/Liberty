use super::channel_object::ChannelBase;
use crate::mathematics::{quat_from_wxyz, quat_to_wxyz};
use glam::Quat;

#[derive(Clone, Debug)]
pub(crate) struct QuaternionStream {
    pub(crate) last_result: [f32; 4_usize],
}

impl QuaternionStream {
    pub(crate) fn new() -> QuaternionStream {
        QuaternionStream {
            last_result: [1.0, 0.0, 0.0, 0.0],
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
        let mut result = quat_from_wxyz(base_value).slerp(quat_from_wxyz(next_value), ratio);

        if base.weight != 1.0 {
            result = Quat::IDENTITY.slerp(result, base.weight);
        }
        quat_to_wxyz(result, destination);
    }
}
