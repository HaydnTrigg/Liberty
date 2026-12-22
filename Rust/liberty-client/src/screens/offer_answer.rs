#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum OfferAnswer {
    #[default]
    Accepted = 0,
    Declined = 1,
}
