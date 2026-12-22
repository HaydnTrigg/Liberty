#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FactionLegality {
    #[default]
    Unknown = 0,
    Lawful = 1,
    Unlawful = 2,
}
