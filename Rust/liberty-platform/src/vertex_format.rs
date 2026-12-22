crate::open_flags! {
    pub struct VertexFormat(u32) {
        None = 0,
        Xyz = 0x002,
        XyzRhw = 0x004,
        XyzB1 = 0x006,
        XyzB2 = 0x008,
        XyzB3 = 0x00A,
        XyzB4 = 0x00C,
        XyzB5 = 0x00E,
        PositionKindMask = 0x00E,
        PositionMask = 0x400E,
        Normal = 0x010,
        PointSize = 0x020,
        Diffuse = 0x040,
        Specular = 0x080,
        Texture1 = 0x100,
        Texture2 = 0x200,
        TextureCountMask = 0xF00,
    }
}
