#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord)]
pub(crate) enum FaceGroupPass {
    Opacity,
    Translucent,
    TwoSided,
    NoOpacityPass,
    #[default]
    NoMaterial,
}
