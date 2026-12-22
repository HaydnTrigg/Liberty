#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i16)]
pub enum LodLevel {
    NotDrawn = -1,
    #[default]
    Near = 0,
    BeyondRenderDistance = 1,
    BeyondLodRange = 2,
}
