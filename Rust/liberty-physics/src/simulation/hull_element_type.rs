#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum HullElementType {
    #[default]
    Polygon = 0,
    ObjectPairWatcher = 1,
    ObjectPairConnector = 2,
}
