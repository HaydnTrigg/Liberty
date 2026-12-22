liberty_platform::open_enum! {
    pub struct EncounterState(i32) {
        Any = -1,
        Start = 0,
        Wait = 1,
        Ready = 2,
        Begin = 3,
        Success = 4,
        Failed = 5,
        Done = 6,
        ToPreBattle = 7,
        PreBattle = 8,
        ToMainBattle = 9,
        MainBattle = 10,
        Loot = 11,
    }
}
