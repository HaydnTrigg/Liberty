#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BeamType {
    #[default]
    Spear = 0,
    Bolt = 1,
}
