#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FleeDestinationType {
    #[default]
    None = 0,
    Object = 1,
    Dock = 2,
    Position = 3,
}
