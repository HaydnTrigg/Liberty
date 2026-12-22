#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GroupRequest {
    #[default]
    None = 0,
    Trade = 1,
    Group = 2,
}
