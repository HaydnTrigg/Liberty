#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BeamTrailTexture {
    #[default]
    Wide = 0,
    Thin = 1,
}
