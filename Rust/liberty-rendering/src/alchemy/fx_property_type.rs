liberty_platform::open_enum! {
    pub struct FxPropertyType(u16) {
        Bool = 0x001,
        Int = 0x002,
        Float = 0x003,
        RampSingle = 0x100,
        RampColor = 0x101,
        AnimatedSingle = 0x102,
        String = 0x103,
        Blend = 0x104,
        Transform = 0x105,
        RampSingleRamp = 0x200,
        RampColorRamp = 0x201,
        AnimatedSingleRamp = 0x202,
    }
}
