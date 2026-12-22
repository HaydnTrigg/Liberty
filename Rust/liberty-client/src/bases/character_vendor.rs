#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CharacterVendor {
    #[default]
    None = 0,
    Bartender = 1,
    Trader = 2,
    ShipDealer = 3,
    EquipmentDealer = 4,
}
