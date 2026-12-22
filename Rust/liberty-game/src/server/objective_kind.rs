liberty_platform::open_enum! {
    pub struct ObjectiveKind(u32) {
        Active = 1,
        Failed = 2,
        Done = 3,
        Inactive = 4,
        Listed = 8,
        Hidden = 9,
        Step = 10,
    }
}
