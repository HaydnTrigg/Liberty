#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum OfferType {
    #[default]
    Bribe = 0,
    Mission = 1,
    Rumor = 2,
    Knowledge = 3,
}
