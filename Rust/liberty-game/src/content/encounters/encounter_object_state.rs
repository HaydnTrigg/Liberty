#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterObjectState {
    #[default]
    Alive = 0,
    Destroyed = 1,
    Carried = 2,
}
