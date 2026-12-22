liberty_platform::open_flags! {
    pub struct InterfaceState(i32) {
        None = 0,
        TargetOpen = 1,
        StatusOpen = 2,
        WeaponList = 4,
        Cockpit = 8,
        Default = 3,
    }
}
