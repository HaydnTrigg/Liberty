liberty_platform::open_flags! {
    pub struct VisitState(u8) {
        None = 0,
        Seen = 1,
        Infocard = 2,
        Commodities = 4,
        ZoneMineable = 4,
        Equipment = 8,
        ZoneDescribed = 8,
        WreckLooted = 8,
        Ships = 16,
        Wreck = 16,
        Zone = 32,
        Faction = 64,
        Never = 128,
    }
}
