liberty_platform::open_enum! {
    pub struct BlendFactor(u32) {
        Zero = 1,
        One = 2,
        SourceColor = 3,
        InverseSourceColor = 4,
        SourceAlpha = 5,
        InverseSourceAlpha = 6,
        DestinationAlpha = 7,
        InverseDestinationAlpha = 8,
        DestinationColor = 9,
        InverseDestinationColor = 10,
        SourceAlphaSaturate = 11,
        BothSourceAlpha = 12,
        BothInverseSourceAlpha = 13,
    }
}
