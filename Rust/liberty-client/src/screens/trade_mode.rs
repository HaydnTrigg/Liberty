#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TradeMode {
    #[default]
    None = 0,
    Offers = 1,
    Quantity = 2,
    QuantityTyped = 3,
}
