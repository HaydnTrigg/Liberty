#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GateKind {
    #[default]
    None = 0,
    JumpGate = 1,
    JumpHole = 2,
    AirlockGate = 3,
}
