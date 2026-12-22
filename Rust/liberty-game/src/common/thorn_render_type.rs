#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(u32)]
pub enum ThornRenderType {
    #[default]
    Model = 0,
    StarSphere = 1,
    Backdrop = 2,
}
