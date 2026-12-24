use super::channel_object::ChannelBase;
use glam::Vec3;

#[derive(Clone, Debug)]
pub(crate) struct VectorStream {
    pub(crate) last_result: [f32; 3_usize],
}

impl VectorStream {
    pub(crate) fn new() -> VectorStream {
        VectorStream {
            last_result: [0.0; 3_usize],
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
        let mut result = Vec3::from_slice(base_value).lerp(Vec3::from_slice(next_value), ratio);
        result *= base.weight * base.translation_scale;
        result.write_to_slice(destination);
    }
}
