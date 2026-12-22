#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct FxAnimatedKey {
    pub value: f32,
    pub slope_in: f32,
    pub slope_out: f32,
}
