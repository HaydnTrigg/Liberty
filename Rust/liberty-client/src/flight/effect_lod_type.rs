#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EffectLodType {
    #[default]
    None = 0,
    Trail = 1,
    Weapon = 2,
    Small = 3,
    Medium = 4,
    Large = 5,
    SmallDistant = 6,
}
