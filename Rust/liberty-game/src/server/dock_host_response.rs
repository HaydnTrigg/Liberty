liberty_platform::open_enum! {
    pub struct DockHostResponse(i32) {
        Hostile = 0,
        AccessDenied = 1,
        DockDenied = 2,
        DockInUse = 3,
        ProceedDock = 4,
        Dock = 5,
    }
}
