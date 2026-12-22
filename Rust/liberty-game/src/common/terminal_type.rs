#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TerminalType {
    #[default]
    None = 0,
    Berth = 1,
    Unnamed = 2,
    MoorSmall = 3,
    MoorMedium = 4,
    MoorLarge = 5,
    Ring = 6,
    Jump = 7,
    Airlock = 8,
}
