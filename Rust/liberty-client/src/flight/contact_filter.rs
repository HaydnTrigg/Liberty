#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ContactFilter {
    #[default]
    Important = 0,
    Ships = 1,
    Solars = 2,
    Loot = 3,
    All = 4,
}
