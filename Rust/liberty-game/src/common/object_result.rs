#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ObjectResult {
    #[default]
    Ok = 0,
    NotFound = -2,
    NotSupported = -3,
    Invalid = -4,
    Failed = -5,
}
