liberty_platform::open_flags! {
    pub struct VoiceFlags(u32) {
        None = 0,
        Male = 1,
        Female = 2,
        CombatLevel2 = 4,
        Scan = 8,
        HailHailee = 16,
        HailDock = 32,
        DockRequestDock = 64,
        DockRequestDocker = 128,
        Behavior = 256,
        MiscChatter = 512,
        Fidget = 1024,
        CombatDock = 2048,
        RandomMissionShip = 4096,
        MissionCommission = 8192,
        CombatLevel1 = 16384,
        CombatLevel3 = 49156,
    }
}
