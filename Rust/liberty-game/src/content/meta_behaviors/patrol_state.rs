#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PatrolState {
    #[default]
    Start = 0,
    FlyingPath = 1,
    Dock = 2,
    Docking = 3,
    Launch = 4,
    Scanning = 5,
}
