liberty_platform::open_flags! {
    pub struct EquipItemFlags(u8) {
        Equipped = 1,
        CountInt = 4,
        IdShort = 8,
        HardpointName = 16,
        Internal = 32,
        FullStatus = 64,
        One = 128,
    }
}
