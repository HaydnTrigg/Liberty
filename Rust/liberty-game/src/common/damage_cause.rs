liberty_platform::open_enum! {
    pub struct DamageCause(i32) {
        Unknown = 0,
        Collision = 1,
        Gun = 2,
        GuidedHit = 3,
        Explosion = 4,
        Missile = 5,
        CruiseDisruptor = 6,
        Mine = 7,
        Suicide = 8,
        NonCombat = 9,
        Repair = 10,
        RepairKit = 11,
        ShieldBattery = 12,
        Decay = 13,
        Fuse = 14,
        Tractor = 15,
        DrainShields = 16,
        Admin = 17,
        State = 18,
        Recovery = 19,
    }
}
