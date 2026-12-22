liberty_platform::open_enum! {
    pub struct VisitedMissionState(i32) {
        None = 0,
        Running = 1,
        Succeeded = 2,
        Failed = 3,
        Aborted = 4,
    }
}
