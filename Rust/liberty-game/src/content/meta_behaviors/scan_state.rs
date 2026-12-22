#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ScanState {
    #[default]
    Off = 0,
    Searching = 1,
    Approaching = 2,
    InRange = 3,
    Reapproaching = 4,
    Announcing = 5,
    Scanning = 6,
    ReportingCargo = 7,
    AwaitingResponse = 8,
    CargoDropped = 9,
    Collecting = 10,
    CargoHoldFull = 11,
    Angry = 12,
}
