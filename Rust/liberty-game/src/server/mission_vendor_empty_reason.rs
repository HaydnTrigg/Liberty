liberty_platform::open_enum! {
    pub struct MissionVendorEmptyReason(i32) {
        HasOffers = 0,
        NoFaction = 1,
        NoDifficulty = 2,
        NotCreated = 3,
        Failed = 4,
    }
}
