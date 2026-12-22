use crate::PropertyIndex;

liberty_platform::open_enum! {
    pub struct LightPropertyIndex(i32) {
        Color = 0,
        Direction = 1,
        Range = 2,
        Cutoff = 3,
        IsOn = 4,
        Infinite = 5,
        Attenuation = 6,
        Theta = 7,
        Type = 8,
        Specular = 9,
        Ambient = 10,
        Diffuse = 11,
    }
}

impl PropertyIndex for LightPropertyIndex {
    fn value(self) -> i32 {
        self.0
    }
}
