use crate::PropertyIndex;

liberty_platform::open_enum! {
    pub struct SpatialPropertyIndex(i32) {
        Position = 0,
        Orientation = 1,
        AxisRotation = 2,
    }
}

impl PropertyIndex for SpatialPropertyIndex {
    fn value(self) -> i32 {
        self.0
    }
}
