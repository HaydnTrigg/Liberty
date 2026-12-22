use super::FixedArray3;

#[derive(Clone, Copy, Debug, Default)]
pub struct FloatTriple {
    pub coordinates: FixedArray3<f32>,
}
