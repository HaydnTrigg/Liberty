#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GlCapability {
    #[default]
    CullFace = 0,
    Lighting = 1,
    Fog = 2,
    DepthTest = 3,
    Blend = 4,
    Texture2D = 5,
}
