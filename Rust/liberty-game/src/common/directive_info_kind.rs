#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DirectiveInfoKind {
    #[default]
    None = 0,
    Behavior = 1,
    Maneuver = 2,
}
