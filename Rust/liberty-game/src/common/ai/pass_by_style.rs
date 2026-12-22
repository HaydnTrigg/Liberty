#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PassByStyle {
    #[default]
    FlyStraight = 0,
    BreakAway = 1,
    EngineKill = 2,
}
