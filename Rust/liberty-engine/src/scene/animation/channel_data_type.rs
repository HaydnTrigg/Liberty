liberty_platform::open_enum! {
    pub struct ChannelDataType(u32) {
        None = 0,
        Float = 1,
        Vector = 2,
        Quaternion = 4,
        VectorAndQuaternion = 6,
        Event = 8,
    }
}
