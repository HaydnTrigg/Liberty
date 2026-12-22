#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DealerKind {
    #[default]
    None = 0,
    Commodities = 1,
    Ships = 2,
    Equipment = 3,
}
