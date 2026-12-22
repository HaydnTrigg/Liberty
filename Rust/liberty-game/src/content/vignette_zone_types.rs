liberty_platform::open_flags! {
    pub struct VignetteZoneTypes(u32) {
        None = 0,
        Open = 1,
        Field = 2,
        Exclusion = 4,
        All = 7,
    }
}
