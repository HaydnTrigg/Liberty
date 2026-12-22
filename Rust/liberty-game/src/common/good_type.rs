#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GoodType {
    None = -1,
    #[default]
    Commodity = 0,
    Equipment = 1,
    ShipHull = 2,
    Ship = 3,
}
