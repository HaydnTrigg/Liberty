#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FieldTargeting {
    #[default]
    Never = 0,
    LowDensity = 1,
    HighDensity = 2,
    Always = 3,
}
