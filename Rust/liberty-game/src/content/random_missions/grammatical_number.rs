#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GrammaticalNumber {
    #[default]
    Singular = 0,
    Plural = 1,
    Any = 2,
}
