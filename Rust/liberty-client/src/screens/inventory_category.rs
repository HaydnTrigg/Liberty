#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum InventoryCategory {
    All = -1,
    #[default]
    Weapons = 0,
    Ammo = 1,
    Equipment = 2,
    Internal = 3,
    Commodities = 4,
    NotTraded = 5,
}
