#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BeamHeadTexture {
    #[default]
    Star = 0,
    Ball = 1,
}
