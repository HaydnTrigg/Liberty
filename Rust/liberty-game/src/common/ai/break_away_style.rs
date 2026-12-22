#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BreakAwayStyle {
    #[default]
    Sideways = 0,
    Outrun = 1,
    Reverse = 2,
}
