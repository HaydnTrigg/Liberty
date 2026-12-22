#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DealIcon {
    #[default]
    SellGood = 0,
    SellBad = 1,
    SellAverage = 2,
    BuyGood = 3,
    BuyBad = 4,
    BuyAverage = 5,
}
