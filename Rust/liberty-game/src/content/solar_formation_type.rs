#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SolarFormationType {
    None = -1,
    #[default]
    BigSolar = 0,
    BattleBackground = 1,
    DefensiveOutpost = 2,
    LootGroup = 3,
}
