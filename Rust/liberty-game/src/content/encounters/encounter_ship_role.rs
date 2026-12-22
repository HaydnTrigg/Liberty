#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterShipRole {
    #[default]
    None = 0,
    Defensive = 1,
    Big = 2,
}
