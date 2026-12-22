#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterKind {
    #[default]
    DestroySolars = 0,
    AssassinateShip = 1,
    AssassinateSolar = 2,
}
