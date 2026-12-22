#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MunitionKind {
    #[default]
    Other = 0,
    Seeking = 1,
    Torpedo = 2,
    CruiseDisruptor = 3,
}
