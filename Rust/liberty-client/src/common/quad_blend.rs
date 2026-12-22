#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum QuadBlend {
    #[default]
    None = 0,
    Additive = 1,
    Alpha = 2,
}
