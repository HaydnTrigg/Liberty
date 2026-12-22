use crate::PropertyIndex;

liberty_platform::open_enum! {
    pub struct CameraPropertyIndex(i32) {
        HorizontalFov = 0,
        Near = 1,
        Far = 2,
        Aspect = 3,
    }
}

impl PropertyIndex for CameraPropertyIndex {
    fn value(self) -> i32 {
        self.0
    }
}
