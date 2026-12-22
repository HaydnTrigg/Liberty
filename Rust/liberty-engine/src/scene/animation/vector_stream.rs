use super::channel_object::ChannelBase;
use crate::mathematics::Vector;

#[derive(Clone, Debug)]
pub(crate) struct VectorStream {
    pub(crate) last_result: [f32; Vector::FLOAT_COUNT as usize],
}

impl VectorStream {
    pub(crate) fn new() -> VectorStream {
        VectorStream {
            last_result: [0.0; Vector::FLOAT_COUNT as usize],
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
        let base_vector = Vector::from(base_value);
        let mut result = base_vector + (Vector::from(next_value) - base_vector) * ratio;
        result *= base.weight * base.translation_scale;
        result.copy_to(destination);
    }
}
