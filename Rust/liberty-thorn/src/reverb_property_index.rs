use crate::PropertyIndex;

liberty_platform::open_enum! {
    pub struct ReverbPropertyIndex(i32) {
        Environment = 0,
        Volume = 1,
        Decay = 2,
        Damping = 3,
    }
}

impl PropertyIndex for ReverbPropertyIndex {
    fn value(self) -> i32 {
        self.0
    }
}
