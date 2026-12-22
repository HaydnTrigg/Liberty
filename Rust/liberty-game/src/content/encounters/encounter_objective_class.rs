#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterObjectiveClass {
    #[default]
    Place = 0,
    Objects = 1,
    Timed = 2,
}
