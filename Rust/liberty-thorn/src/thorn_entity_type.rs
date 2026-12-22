liberty_platform::open_enum! {
    pub struct ThornEntityType(i32) {
        Invalid = 0,
        Compound = 1,
        Deformable = 2,
        Camera = 3,
        Monitor = 4,
        Light = 5,
        Sound = 6,
        Marker = 7,
        Hardpoint = 8,
        Scene = 9,
        SubScene = 10,
        MotionPath = 11,
        Deleted = 12,
        ParticleSystem = 13,
    }
}
