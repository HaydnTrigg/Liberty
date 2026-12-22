#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum JumpState {
    #[default]
    None = 0,
    JumpOut = 1,
    OutTunnel = 2,
    InTunnel = 3,
    JumpIn = 4,
    Done = 5,
}
