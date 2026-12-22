use crate::PropertyIndex;

liberty_platform::open_enum! {
    pub struct FogPropertyIndex(i32) {
        IsOn = 0,
        Table = 1,
        Color = 2,
        Mode = 3,
        Start = 4,
        End = 5,
        Density = 6,
    }
}

impl PropertyIndex for FogPropertyIndex {
    fn value(self) -> i32 {
        self.0
    }
}
