#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DodgeStyle {
    #[default]
    Waggle = 0,
    RandomTurn = 1,
    Slide = 2,
    Corkscrew = 3,
}
