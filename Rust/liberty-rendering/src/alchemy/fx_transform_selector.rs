#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum FxTransformSelector {
    #[default]
    World,
    Local,
}
