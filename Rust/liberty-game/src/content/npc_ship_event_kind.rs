#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NpcShipEventKind {
    #[default]
    Quiet = 0,
    Lead = 1,
    Tether = 2,
}
