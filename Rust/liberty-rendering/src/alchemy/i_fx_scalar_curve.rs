pub(crate) trait IFxScalarCurve {
    fn sample(&self, time: f32) -> f32;
}
