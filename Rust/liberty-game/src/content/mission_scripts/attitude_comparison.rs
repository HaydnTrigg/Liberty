#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum AttitudeComparison {
    #[default]
    AtMost = 0,
    AtLeast = 1,
    Exactly = 2,
}
