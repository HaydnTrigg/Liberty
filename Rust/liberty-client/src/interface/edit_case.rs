#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EditCase {
    #[default]
    None = 0,
    Upper = 1,
    Lower = 2,
}
