liberty_platform::open_enum! {
    pub struct MissionState(i32) {
        Unknown = -1,
        Failed = 0,
        Succeeded = 1,
        Running = 2,
        Mission01a = 3,
        Mission01b = 4,
    }
}
