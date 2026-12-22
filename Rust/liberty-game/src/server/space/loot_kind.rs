liberty_platform::open_enum! {
    pub struct LootKind(u32) {
        None = 0,
        Jettisoned = 1,
        Dropped = 2,
        Spawned = 3,
        Content = 4,
        Existing = 5,
    }
}
