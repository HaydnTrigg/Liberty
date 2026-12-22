#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TradeState {
    #[default]
    Approaching = 0,
    Dock = 1,
    Docking = 2,
    Launch = 3,
}
