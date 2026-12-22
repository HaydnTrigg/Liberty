#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum WeaponKind {
    #[default]
    Gun = 0,
    MissileLauncher = 1,
    TorpedoLauncher = 2,
    MineDropper = 3,
    CruiseDisruptor = 4,
    Unknown = 5,
}
