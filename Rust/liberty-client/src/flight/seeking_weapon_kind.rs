#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SeekingWeaponKind {
    #[default]
    Missile = 0,
    Torpedo = 1,
    CruiseDisruptor = 2,
}
