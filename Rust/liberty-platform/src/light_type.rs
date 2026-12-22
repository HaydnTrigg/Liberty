crate::open_enum! {
    pub struct LightType(i32) {
        Ambient = -2,
        Invalid = -1,
        Point = 1,
        Spot = 2,
        Directional = 3,
    }
}
