#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterPartKind {
    #[default]
    None = 0,
    BonusLoot = 1,
    CriticalLoot = 2,
}
