#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum MinDistanceStatus {
    #[default]
    Uninitialized = 0,
    Invalid = 1,
    Exact = 2,
    HullRecursive = 3,
    Hull = 4,
}
