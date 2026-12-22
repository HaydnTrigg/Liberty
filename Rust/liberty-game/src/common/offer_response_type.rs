#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum OfferResponseType {
    #[default]
    None = 0,
    Character = 1,
    Vendor = 2,
}
