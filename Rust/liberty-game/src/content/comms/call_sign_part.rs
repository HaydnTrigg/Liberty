#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CallSignPart {
    #[default]
    Kind = 0,
    Designation = 1,
    Wing = 2,
    Number = 3,
}
