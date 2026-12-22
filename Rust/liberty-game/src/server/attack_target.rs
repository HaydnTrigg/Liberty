#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum AttackTarget {
    #[default]
    Fighter = 0,
    Freighter = 1,
    Transport = 2,
    Gunboat = 3,
    Cruiser = 4,
    Capital = 5,
    Tradelane = 6,
    JumpGate = 7,
    WeaponsPlatform = 8,
    DestroyableDepot = 9,
    Solar = 10,
    Anything = 11,
    End = 12,
}
