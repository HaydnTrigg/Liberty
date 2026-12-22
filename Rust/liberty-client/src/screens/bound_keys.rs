#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BoundKeys {
    #[default]
    NoCommand = 0,
    FirstKeyOnly = 1,
    Both = 2,
    None = 3,
}
