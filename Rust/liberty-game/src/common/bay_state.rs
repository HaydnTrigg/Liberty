#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BayState {
    #[default]
    Closed = 0,
    Closing = 1,
    Open = 2,
    Opening = 3,
}
