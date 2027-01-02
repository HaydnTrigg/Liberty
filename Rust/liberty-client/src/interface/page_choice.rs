#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PageChoice {
    Back = -1,
    #[default]
    None = 0,
    Next = 1,
    Account = 2,
}
