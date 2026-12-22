liberty_platform::open_flags! {
    pub struct FireWeaponFlags(u8) {
        XByte = 1,
        XShort = 2,
        YByte = 4,
        YShort = 8,
        ZByte = 16,
        ZShort = 32,
        OneHardpoint = 64,
    }
}
