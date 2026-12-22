#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DockingPortKind {
    #[default]
    None = 0,
    Dock = 1,
    TradeLaneRing = 2,
}
