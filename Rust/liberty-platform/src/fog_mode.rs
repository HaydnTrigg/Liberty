crate::open_enum! {
    pub struct FogMode(u32) {
        None = 0,
        Exponential = 1,
        ExponentialSquared = 2,
        Linear = 3,
    }
}
