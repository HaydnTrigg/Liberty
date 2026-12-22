liberty_platform::open_enum! {
    pub struct StaticBlendMode(i32) {
        Alpha = 1,
        AlphaAdditive = 2,
        ColorSquared = 3,
        ColorSquaredAdditive = 4,
        Premultiplied = 5,
        HalfAdditive = 6,
        Opaque = 7,
    }
}
