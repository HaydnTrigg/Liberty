liberty_platform::open_enum! {
    pub struct TextureAddress(u32) {
        Wrap = 1,
        Mirror = 2,
        Clamp = 3,
        Border = 4,
        MirrorOnce = 5,
    }
}
