#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum LootGoal {
    #[default]
    None = 0,
    Destroy = 1,
    Tractor = 2,
    Return = 3,
}
