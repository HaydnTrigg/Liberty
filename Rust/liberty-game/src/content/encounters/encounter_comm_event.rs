#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterCommEvent {
    #[default]
    None = 0,
    InSpaceInSystem = 1,
    InSpaceNotInSystem = 2,
    PlayerInPreBattleSpawnRange = 3,
    SuccessKilledAllGoingToMain = 4,
    SuccessNotKilledAllGoingToMain = 5,
    PlayerInMainBattleSolarSpawnRange = 6,
    PlayerInMainBattleShipSpawnRange = 7,
    FirstFriendlySpawn = 8,
    FirstDefensiveShipSpawn = 9,
    FirstBigShipSpawn = 10,
    LeftCombatArea = 11,
    ReenteredCombatArea = 12,
    GlobalSuccess = 13,
    GlobalFailCombatRange = 14,
    GlobalFailDestroyedCriticalLoot = 15,
    GlobalFailOther = 16,
}
