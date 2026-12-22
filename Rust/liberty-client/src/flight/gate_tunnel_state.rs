#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GateTunnelState {
    #[default]
    JumpDone = 0,
    JumpOut = 1,
    TunnelOut = 2,
    TunnelIn = 3,
}
