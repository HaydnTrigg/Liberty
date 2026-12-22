#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TradeLaneAccess {
    #[default]
    Allowed = 0,
    Denied = 1,
    OutsideException = 2,
}
