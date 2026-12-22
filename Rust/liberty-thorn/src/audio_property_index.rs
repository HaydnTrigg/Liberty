use crate::PropertyIndex;

liberty_platform::open_enum! {
    pub struct AudioPropertyIndex(i32) {
        Attenuation = 0,
        Pan = 1,
        MinimumDistance = 2,
        MaximumDistance = 3,
        InsideConeAngle = 4,
        OutsideConeAngle = 5,
        OutsideConeAttenuation = 6,
        ReverbMix = 7,
    }
}

impl PropertyIndex for AudioPropertyIndex {
    fn value(self) -> i32 {
        self.0
    }
}
