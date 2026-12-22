#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DodgeMissileStyle {
    None = -1,
    #[default]
    Afterburner = 0,
    Turn = 1,
    Nudge = 2,
}
