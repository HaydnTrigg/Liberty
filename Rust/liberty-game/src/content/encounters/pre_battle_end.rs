#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PreBattleEnd {
    #[default]
    None = 0,
    Time = 1,
    ShipCount = 2,
    BigShipHealth = 3,
}
