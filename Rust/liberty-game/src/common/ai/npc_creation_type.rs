#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NpcCreationType {
    #[default]
    Population = 0,
    Encounter = 1,
    Mission = 2,
    Other = 3,
}
