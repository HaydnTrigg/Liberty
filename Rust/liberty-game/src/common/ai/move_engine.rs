#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MoveEngine {
    #[default]
    Main = 0,
    Nudge = 1,
    Cruise = 2,
}
