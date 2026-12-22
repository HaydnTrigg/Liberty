#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum OfferDialogMode {
    #[default]
    Mission = 0,
    Bribe = 1,
    Rumor = 2,
    InformationOffer = 3,
    Information = 4,
}
