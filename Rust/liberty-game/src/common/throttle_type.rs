#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ThrottleType {
    #[default]
    Engine = 0,
    Cruise = 1,
}
