#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum Posture {
    None = -1,
    #[default]
    Stand = 0,
    SitLow = 1,
    SitHigh = 2,
    Special = 3,
}
