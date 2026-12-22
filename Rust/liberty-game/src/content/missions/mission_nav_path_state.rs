#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MissionNavPathState {
    #[default]
    None = 0,
    Loaded = 1,
    New = 2,
    Sent = 3,
    Waiting = 4,
    Arrived = 5,
}
