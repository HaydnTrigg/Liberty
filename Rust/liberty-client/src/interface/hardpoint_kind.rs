#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum HardpointKind {
    #[default]
    Weapon = 0,
    Equipment = 1,
    Other = 2,
}
