crate::open_enum! {
    pub struct PrimitiveType(u32) {
        PointList = 1,
        LineList = 2,
        LineStrip = 3,
        TriangleList = 4,
        TriangleStrip = 5,
        TriangleFan = 6,
    }
}
