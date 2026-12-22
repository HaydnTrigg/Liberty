#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum Gender {
    #[default]
    None = 0,
    Male = 1,
    Female = 2,
}
