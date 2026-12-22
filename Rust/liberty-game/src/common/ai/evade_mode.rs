#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EvadeMode {
    #[default]
    None = 0,
    Dodge = 1,
    Break = 2,
    BrakeReverse = 3,
    Missile = 4,
}
