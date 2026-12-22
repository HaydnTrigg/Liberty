#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipGroupSpawnKind {
    #[default]
    WithPrevious = 0,
    AfterStart = 1,
    AfterPrevious = 2,
    ShipsLeft = 3,
}
